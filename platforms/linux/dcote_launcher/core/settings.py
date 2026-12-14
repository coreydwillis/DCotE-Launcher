"""The game's settings file, Enhancements.cfg in the data folder of DCoTE Recomp: one "key=value" on each line, and comments
that start with #. The game's own menus write the same file. The macOS launcher does the same (Settings.swift)."""
import os
from pathlib import Path
from typing import Dict

from . import data

# the bits of skip_intro_videos, and the texts of their names
INTROS = [(1, "intro_legal"), (2, "intro_beth_logo"), (4, "intro_hf_logo"), (8, "intro_warning"), (16, "intro_cocdcote_logo")]
INTROS_ALL, INTROS_RECOMMENDED = 31, 3


def limits(key: str):
    """The lowest value, the highest value and the default of a setting."""
    return data.load("settings.json")[key]


def keys():
    return [k for k in data.load("settings.json") if not k.startswith("_")]


def _parse(line: str):
    line = line.strip()
    if line.startswith("#") or "=" not in line:
        return None, None
    key, value = line.split("=", 1)
    return key, value


class Settings:
    def __init__(self, text: str = ""):
        self.values: Dict[str, int] = {}
        known = set(keys())
        for line in text.splitlines():
            key, value = _parse(line)
            if key not in known:
                continue
            try:
                number = int(value)
            except ValueError:
                continue
            low, high, _ = limits(key)
            if low <= number <= high:         # the game passes over the others as well
                self.values[key] = number

    def __getitem__(self, key: str) -> int:
        return self.values.get(key, limits(key)[2])


def changed_text(old: str, changes: Dict[str, int]) -> str:
    """The file's text with some settings changed. Every other line stays."""
    left = {k: min(max(v, limits(k)[0]), limits(k)[1]) for k, v in changes.items()}
    written, lines = set(), []
    for line in old.splitlines():
        key, _ = _parse(line)
        if key in written:                    # a key that is there twice is written once
            continue
        if key in left:
            line = f"{key}={left.pop(key)}"
            written.add(key)
        if line.strip():
            lines.append(line)
    lines += [f"{k}={left[k]}" for k in sorted(left)]
    return "\n".join(lines) + "\n"


def _read(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8")
    except FileNotFoundError:
        return ""


def load(path: Path) -> Settings:
    return Settings(_read(path))


def replace_file(path: Path, content: bytes) -> None:
    """Writes a file in one step, so the game never reads half of it."""
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_name(path.name + ".tmp")
    tmp.write_bytes(content)
    os.replace(tmp, path)


def change(path: Path, changes: Dict[str, int]) -> Settings:
    """Changes only these settings. The file is read again first, because the game may have written it."""
    text = changed_text(_read(path), changes)
    replace_file(path, text.encode("utf-8"))
    return Settings(text)
