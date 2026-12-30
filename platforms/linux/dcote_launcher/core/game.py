"""Finds the Windows game in Wine, Proton, Heroic, Lutris, Bottles and Steam folders, and checks its version.

Mirrors Game.Check in src/common/Game.cs: the code signatures the fixes need decide whether a build can be used, and
the list of tested builds tells "tested" from "compatible". Nothing here changes the game.
"""
import glob
import hashlib
import json
import os
from dataclasses import dataclass, field
from pathlib import Path
from typing import Iterable, List, Optional

from . import data
from .i18n import t


@dataclass
class GameCheck:
    ok: bool = False
    tested: bool = False
    large_address_aware: bool = False
    version: str = ""
    problems: List[str] = field(default_factory=list)


@dataclass
class FoundGame:
    folder: Path
    runner: str             # wine, heroic, lutris, bottles, steam, crossover, whisky, manual
    check: GameCheck


def find_file(folder: Path, relative: str) -> Optional[Path]:
    """The file at a Windows-style relative path, matching names without regard to case, as Windows does."""
    current = folder
    for part in relative.replace("\\", "/").split("/"):
        exact = current / part
        if os.path.exists(exact):             # False, too, in a folder that can't be read
            current = exact
            continue
        try:
            match = next((c for c in current.iterdir() if c.name.lower() == part.lower()), None)
        except OSError:
            return None
        if match is None:
            return None
        current = match
    return current


# ---- version check --------------------------------------------------------------------------------------------

def _characteristics_offset(exe: bytes) -> int:
    if len(exe) < 0x40 or exe[:2] != b"MZ":
        return -1
    pe = int.from_bytes(exe[0x3C:0x40], "little")
    if pe <= 0 or pe + 0x18 > len(exe) or exe[pe:pe + 2] != b"PE":
        return -1
    return pe + 0x16


def is_large_address_aware(exe: bytes) -> bool:
    at = _characteristics_offset(exe)
    return at > 0 and (exe[at] & 0x20) != 0


def normalized_sha1(exe: bytes) -> str:
    """SHA1 of the exe with the Large Address Aware bit cleared, so a patched exe matches its original."""
    at = _characteristics_offset(exe)
    copy = bytearray(exe)
    if at > 0:
        copy[at] &= ~0x20 & 0xFF
    return hashlib.sha1(copy).hexdigest().upper()


def _pattern(text: str):
    return [None if b == "??" else int(b, 16) for b in text.split()]


def find_pattern(buf: bytes, pattern) -> int:
    """Index of the first match of a byte pattern with wildcards (None), or -1."""
    # search for the longest run without wildcards, then compare the rest
    best, run_start = (0, 0), None
    for i, b in enumerate(pattern + [None]):
        if b is not None and run_start is None:
            run_start = i
        elif b is None and run_start is not None:
            if i - run_start > best[1] - best[0]:
                best = (run_start, i)
            run_start = None
    offset = best[0]
    anchor = bytes(pattern[best[0]:best[1]])
    at = buf.find(anchor, offset)
    while at >= 0:
        i = at - offset
        if i + len(pattern) <= len(buf) and all(p is None or buf[i + j] == p for j, p in enumerate(pattern)):
            return i
        at = buf.find(anchor, at + 1)
    return -1


def check(folder) -> GameCheck:
    info = data.game_info()
    c = GameCheck()
    folder = Path(folder) if folder else None
    if folder is None or not folder.is_dir():
        c.problems.append(t("chk_nodir"))
        return c
    exe_path = find_file(folder, info["exe"])
    if exe_path is None or not exe_path.is_file():
        c.problems.append(t("chk_missing", info["exe"].replace("/", os.sep)))
        return c
    exe = exe_path.read_bytes()
    for name, patterns in info["signatures"].items():
        if any(find_pattern(exe, _pattern(p)) < 0 for p in patterns):
            c.problems.append(t("chk_sig", name))
    for required in info["required"]:
        if find_file(folder, required) is None:
            c.problems.append(t("chk_missing", required.replace("/", os.sep)))
    tested = info["tested"].get(normalized_sha1(exe))
    c.tested = tested is not None
    c.version = tested or "CoCMainWin32.exe (" + t("chk_unknown_build") + ")"
    c.large_address_aware = is_large_address_aware(exe)
    c.ok = not c.problems
    return c


# ---- search ---------------------------------------------------------------------------------------------------

def _expand(path: str, home: Path) -> List[Path]:
    full = str(home) + path[1:] if path.startswith("~") else path
    return sorted(Path(p) for p in glob.glob(glob.escape(full).replace(glob.escape("*"), "*")) if os.path.isdir(p))


def game_folders(root: Path, depth: int, skip: set) -> Iterable[Path]:
    """Folders under root, at most depth levels down, that hold Engine/CoCMainWin32.exe."""
    exe = data.game_info()["exe"]
    stack = [(root, 0)]
    while stack:
        folder, level = stack.pop()
        if find_file(folder, exe) is not None:
            yield folder
            continue
        if level >= depth:
            continue
        try:
            children = sorted((c for c in folder.iterdir() if c.is_dir() and not c.is_symlink()), reverse=True)
        except OSError:
            continue
        stack.extend((c, level + 1) for c in children if c.name not in skip)


def _alone(folder: Path) -> bool:
    """A Flatpak sees a folder that the player chose as /run/user/<id>/doc/<key>/<name>, with nothing else in <key>."""
    return folder.parent in (Path(os.environ.get("XDG_RUNTIME_DIR", "/run/user")) / "doc", Path("/run/flatpak/doc"))


def real_path(folder: Path) -> str:
    """The folder as the player knows it, also when a Flatpak sees it somewhere else."""
    try:
        return os.getxattr(folder, "user.document-portal.host-path").rstrip(b"\0").decode() or str(folder)
    except (OSError, AttributeError, UnicodeDecodeError):
        return str(folder)


def game_folder(chosen: Path) -> Path:
    """The folder that contains Engine, also when the player chose Engine itself or a folder around the game."""
    exe = data.game_info()["exe"]
    if find_file(chosen, exe) is not None:
        return chosen
    if chosen.name.lower() == "engine" and not _alone(chosen.parent) and find_file(chosen.parent, exe) is not None:
        return chosen.parent
    return next(iter(game_folders(chosen, 2, set())), chosen)


def _heroic_paths(installed: Path) -> List[Path]:
    try:
        doc = json.loads(installed.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return []
    entries = doc.get("installed", []) if isinstance(doc, dict) else doc
    return [Path(e["install_path"]) for e in entries if isinstance(e, dict) and e.get("install_path")]


def search(platform_key: str = "linux", home: Optional[Path] = None) -> List[FoundGame]:
    """Every copy of the game found in the usual places, best first: usable and tested builds lead."""
    info = data.game_info()
    home = home or Path.home()
    skip = set(info.get("skip", []))
    found, seen = [], set()

    def add(folder: Path, runner: str):
        key = os.path.realpath(folder)
        if key in seen:
            return
        seen.add(key)
        found.append(FoundGame(folder, runner, check(folder)))

    for place in info["search"][platform_key]:
        if "installed" in place:
            for installed in _expand(os.path.dirname(place["installed"]), home):
                for path in _heroic_paths(installed / os.path.basename(place["installed"])):
                    if find_file(path, info["exe"]) is not None:
                        add(path, place["runner"])
            continue
        for root in _expand(place["path"], home):
            for folder in game_folders(root, place.get("depth", 3), skip):
                add(folder, place["runner"])
    found.sort(key=lambda g: (not g.check.ok, not g.check.tested))
    return found
