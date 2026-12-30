"""Installs a newer release over the launcher that runs, as macOS does (platforms/macos SelfUpdate.swift). For the
launcher that install.sh put in a prefix (~/.local by default); the Flatpak and a launcher that runs from where it was
unpacked only open the release page. The steps:
  1. place: where the launcher is, and whether this account can change it; make_folder: a hidden folder beside it, on
     the same disk, so that moving the old launcher aside is one rename
  2. download: the release's .tar.xz into it, then verify: its size and SHA-256 against what GitHub lists for it
  3. unpack: the archive, with nothing outside its folder; check: the new launcher's version is the release's
  4. install: move the old launcher into the folder, run the new install.sh with the same prefix, then start a small
     script that starts the new launcher once this process ended. The new one makes the file in DCOTE_UPDATE_STARTED
     (confirm_started), and the script deletes the folder with the old one. If that file isn't there after two minutes,
     the script puts the old launcher back, starts it, and leaves a note for take_failed_update.
DCoTE Recomp is in the launcher's folder (helpers), so it's replaced with it.
"""
import hashlib
import os
import re
import shutil
import subprocess
import tarfile
import uuid
from dataclasses import dataclass
from pathlib import Path
from typing import Optional

from . import config

FOLDER_PREFIX = ".dcote-launcher-update-"
STARTED_VARIABLE = "DCOTE_UPDATE_STARTED"
START_SECONDS = 120
TOP = "DCoTE_Launcher"                       # the folder in the archive, see build.sh


@dataclass(frozen=True)
class Asset:
    name: str
    url: str
    sha256: str
    size: int


class UpdateError(Exception):
    """The message is for the player."""


def launcher_folder() -> Path:
    """The folder with dcote_launcher and dcote-launcher: prefix/share/dcote-launcher once installed."""
    return Path(__file__).resolve().parents[2]


def failed_note() -> Path:
    return config.config_path().parent / "update-failed"


# ---- 1 ----

def place(lib: Path) -> str:
    """'ok', 'flatpak', 'not_installed' (it runs from where it was unpacked, or from a checkout) or 'no_write'."""
    if os.environ.get("FLATPAK_ID"):
        return "flatpak"
    if lib.name != "dcote-launcher" or lib.parent.name != "share" or not (lib / "dcote-launcher").is_file():
        return "not_installed"
    command = lib.parent.parent / "bin" / "dcote-launcher"
    if not command.is_symlink() or command.resolve() != (lib / "dcote-launcher").resolve():
        return "not_installed"
    # moving a folder changes both it and the folder it's in; install.sh changes the command's link too
    if all(os.access(p, os.W_OK) for p in (lib.parent, lib, command.parent)):
        return "ok"
    return "no_write"


def make_folder(lib: Path) -> Path:
    """A new folder beside the launcher. Folders that earlier updates left go first."""
    for old in lib.parent.glob(FOLDER_PREFIX + "*"):
        shutil.rmtree(old, ignore_errors=True)
    folder = lib.parent / (FOLDER_PREFIX + uuid.uuid4().hex)
    folder.mkdir()
    return folder


# ---- what GitHub lists ----

def setup_asset(doc: dict, repo: str) -> Optional[Asset]:
    """The release's Linux download, only with its SHA-256, and only from this repository's release."""
    tag = str(doc.get("tag_name", ""))
    version = tag.lstrip("v")
    if doc.get("prerelease") or doc.get("draft") or not re.fullmatch(r"\d+(\.\d+)*", version):
        return None
    name = "DCoTE_Launcher_%s_Linux.tar.xz" % version
    for a in doc.get("assets", []):
        if not isinstance(a, dict) or a.get("name") != name:
            continue
        url, size, digest = a.get("browser_download_url"), a.get("size"), str(a.get("digest") or "")
        match = re.fullmatch(r"sha256:([0-9a-f]{64})", digest)
        if url == "%s/releases/download/%s/%s" % (repo, tag, name) and isinstance(size, int) and size > 0 and match:
            return Asset(name, url, match.group(1), size)
    return None


# ---- 2 ----

def download(asset: Asset, folder: Path, job) -> Path:
    """job: a tools.Job, which can cancel it and gets the progress."""
    import urllib.error
    import urllib.request
    file = folder / asset.name
    request = urllib.request.Request(asset.url, headers={"User-Agent": "DCoTE-Launcher"})
    try:
        with urllib.request.urlopen(request, timeout=30) as answer, open(file, "wb") as out:
            done = 0
            while True:
                job.check()
                part = answer.read(65536)
                if not part:
                    break
                out.write(part)
                done += len(part)
                if done > asset.size:
                    break
                job.progress(done / asset.size)
    except (urllib.error.URLError, OSError) as e:
        from .i18n import t
        raise UpdateError(t("upd_failed")) from e
    verify(file, asset)
    return file


def verify(file: Path, asset: Asset) -> None:
    if file.stat().st_size != asset.size or sha256(file) != asset.sha256:
        file.unlink()
        from .i18n import t
        raise UpdateError(t("mac_upd_bad_file"))


def sha256(file: Path) -> str:
    digest = hashlib.sha256()
    with open(file, "rb") as f:
        for part in iter(lambda: f.read(1 << 20), b""):
            digest.update(part)
    return digest.hexdigest()


# ---- 3 ----

def unpack(archive: Path, folder: Path) -> Path:
    """The archive's DCoTE_Launcher folder, unpacked into folder/new. Nothing may point outside it."""
    target = folder / "new"
    target.mkdir()
    with tarfile.open(archive, "r:xz") as tar:
        members = tar.getmembers()
        for m in members:
            path = Path(m.name)
            if path.is_absolute() or ".." in path.parts or path.parts[:1] != (TOP,) or not (m.isfile() or m.isdir() or m.issym()):
                raise UpdateError("unexpected entry in the download: " + m.name)
            if m.issym():
                link = os.path.normpath(path.parent / m.linkname)
                if os.path.isabs(m.linkname) or link.split(os.sep)[0] != TOP:
                    raise UpdateError("unexpected link in the download: " + m.name)
        if hasattr(tarfile, "data_filter"):
            tar.extractall(target, members, filter="data")
        else:                                  # Python 3.10 before 3.10.12
            tar.extractall(target, members)
    return target / TOP


def check(new: Path, version: str) -> None:
    """The new launcher is complete, and it's the version that GitHub lists."""
    import json
    try:
        product = json.loads((new / "dcote_launcher/data/shared/product.json").read_text(encoding="utf-8"))
    except (OSError, ValueError):
        product = {}
    if not (new / "install.sh").is_file() or product.get("version") != version:
        from .i18n import t
        raise UpdateError(t("mac_upd_bad_file"))


# ---- 4 ----

# $1 the launcher's pid, $2 its command, $3 the folder, $4 the launcher's folder, $5 the note, $6 the old version, $7
# tenths of a second to wait for the start. Every path is an argument, so no character in one can change the script.
RELAUNCH = r"""
i=0
while kill -0 "$1" 2>/dev/null && [ "$i" -lt 600 ]; do i=$((i + 1)); sleep 0.1; done
started="$3/started"
DCOTE_UPDATE_STARTED="$started" "$2" > /dev/null 2>&1 &
new=$!
i=0
while [ ! -e "$started" ] && [ "$i" -lt "$7" ]; do i=$((i + 1)); sleep 0.1; done
if [ -e "$started" ]; then rm -rf "$3"; exit 0; fi
# the new version didn't start: the old one comes back
kill "$new" 2> /dev/null
if mv "$4" "$3/failed" && mv "$3/old" "$4"; then
    mkdir -p "$(dirname "$5")" && printf '%s' "$6" > "$5"
    "$2" > /dev/null 2>&1 &
    rm -rf "$3"
fi
"""


def install(new: Path, lib: Path, folder: Path, version: str, pid: int, wait: int = START_SECONDS) -> None:
    """Moves the launcher at lib aside, installs the new one in its place, and starts the script that starts it once
    process pid ended. version: the one that runs now. When install.sh fails, the old launcher comes back."""
    prefix = lib.parent.parent
    command = prefix / "bin" / "dcote-launcher"
    old = folder / "old"
    os.rename(lib, old)
    result = subprocess.run(["/bin/sh", str(new / "install.sh"), "--prefix", str(prefix)], stdin=subprocess.DEVNULL,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    if result.returncode != 0 or not (lib / "dcote-launcher").is_file():
        shutil.rmtree(lib, ignore_errors=True)
        os.rename(old, lib)
        if not command.is_symlink():
            command.symlink_to(lib / "dcote-launcher")
        lines = [line for line in result.stdout.splitlines() if line.strip()]
        raise UpdateError(lines[-1] if lines else "install.sh: %d" % result.returncode)
    subprocess.Popen(["/bin/sh", "-c", RELAUNCH, "sh", str(pid), str(command), str(folder), str(lib), str(failed_note()),
                      version, str(wait * 10)],
                     stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True)


def run(asset: Asset, version: str, have: str, job, game_running) -> None:
    """Steps 1 to 4 for the launcher that runs. game_running(): the game runs now, so its files can't change."""
    from .i18n import t
    lib = launcher_folder()
    folder = make_folder(lib)
    try:
        job.detail(t("mac_upd_downloading"))
        archive = download(asset, folder, job)
        job.check()
        job.detail(t("mac_upd_checking"))
        new = unpack(archive, folder)
        check(new, version)
        job.check()
        if game_running():
            raise UpdateError(t("mac_upd_game_running"))
        job.detail(t("mac_upd_restarting"))
        install(new, lib, folder, have, os.getpid())
    except BaseException:
        shutil.rmtree(folder, ignore_errors=True)
        raise


# ---- after the update ----

def confirm_started(lib: Path) -> bool:
    """Called once the new launcher's window is up: tells the script that it started."""
    value = os.environ.pop(STARTED_VARIABLE, None)           # not for the game
    if not value:
        return False
    file = Path(os.path.normpath(value))
    folder = file.parent
    if file.name != "started" or not folder.name.startswith(FOLDER_PREFIX) or folder.parent != lib.resolve().parent:
        return False
    try:
        file.touch()
        return True
    except OSError:
        return False


def take_failed_update() -> Optional[str]:
    """The version that didn't start, once, when the script put this one back."""
    note = failed_note()
    try:
        text = note.read_text(encoding="utf-8").strip()
        note.unlink()
    except OSError:
        return None
    return text[:32] or None
