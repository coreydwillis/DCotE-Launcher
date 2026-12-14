"""The Czech fan dub: the player's own download goes to mods/.VoicePacks/Czech in the game folder, as on Windows
(src/launcher/CzechDub.cs). The launcher neither has nor downloads it."""
import os
import re
import shutil
import tempfile
import zipfile
from pathlib import Path
from typing import Optional

from . import data
from .game import find_file
from .tools import Job, LauncherError

_SOUND = re.compile(r"(?:Voice|SFX|Music)/(?:[A-Za-z0-9_ !'-]+/)*[A-Za-z0-9_ !'.-]+\.ogg", re.I | re.A)


def download_page() -> str:
    return data.product()["czechDub"]


def available(game: Optional[Path]) -> bool:
    return bool(game) and find_file(game, "mods/.VoicePacks/Czech/.imported") is not None


def add(game: Path, source: Path, job: Job) -> bool:
    """Copies the dub's sounds from its .zip or its unpacked folder. False: the voices aren't in it. The dub that was there
    stays until the new one is complete."""
    packs = (find_file(game, "mods") or game / "mods") / ".VoicePacks"
    packs.mkdir(parents=True, exist_ok=True)
    staged = Path(tempfile.mkdtemp(prefix="Czech.import-", dir=packs))
    try:
        files = set()
        if source.is_dir():
            _from_folder(find_file(source, "Pc Sound") or source, staged, files, job)
        else:
            try:
                _from_zip(source, staged, files, job)
            except (zipfile.BadZipFile, NotImplementedError, RuntimeError) as e:
                raise LauncherError(str(e)) from e
        if not all(any(f.startswith(folder) for f in files) for folder in ("voice/global/", "voice/01_house/")):
            return False
        (staged / ".imported").write_text("")      # the game looks for it
        staged.chmod(0o755)
        target, before = packs / "Czech", packs / "Czech.previous"
        shutil.rmtree(before, ignore_errors=True)
        if target.exists():
            target.rename(before)
        try:
            staged.rename(target)
        except OSError:
            if before.exists():
                before.rename(target)
            raise
        shutil.rmtree(before, ignore_errors=True)
        return True
    finally:
        shutil.rmtree(staged, ignore_errors=True)


def _from_folder(sounds: Path, staged: Path, files: set, job: Job) -> None:
    for folder, _folders, names in os.walk(sounds):
        for name in names:
            job.check()
            file = Path(folder, name)
            relative = file.relative_to(sounds).as_posix()
            if _SOUND.fullmatch(relative) and not file.is_symlink():
                with open(file, "rb") as sound:
                    _copy(sound, relative, staged, files)


def _from_zip(source: Path, staged: Path, files: set, job: Job) -> None:
    with zipfile.ZipFile(source) as z:
        entries = z.infolist()
        for i, entry in enumerate(entries):
            job.check()
            job.progress(i / len(entries))
            name = entry.filename.replace("\\", "/")
            if name.lower().startswith("pc sound/") and _SOUND.fullmatch(name[9:]):
                with z.open(entry) as sound:
                    _copy(sound, name[9:], staged, files)


def _copy(sound, relative: str, staged: Path, files: set) -> None:
    start = sound.read(4)
    if start != b"OggS" or relative.lower() in files:
        raise LauncherError(relative)
    files.add(relative.lower())
    # "Voice" and "voice" are the same folder for the game
    folder = staged / "Pc Sound"
    for part in relative.split("/")[:-1]:
        folder = find_file(folder, part) or folder / part
        folder.mkdir(parents=True, exist_ok=True)
    with open(folder / relative.split("/")[-1], "wb") as out:
        out.write(start)
        shutil.copyfileobj(sound, out)
