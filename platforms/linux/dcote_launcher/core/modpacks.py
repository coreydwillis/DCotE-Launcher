"""Reads the mod packs in the game's mods/ModPacks folder, in the order the Windows launcher keeps.

dcotemod turns packs on and applies them (tools.py). Only add_built_in writes here. The pack format is described in DCoTE Mod Studio's
docs/mod-packs.md, and src/common/ModPacks.cs reads it on Windows.
"""
import hashlib
import json
import shutil
import struct
from dataclasses import dataclass, field
from pathlib import Path
from typing import List, Optional

from . import data
from .game import find_file
from .i18n import t


@dataclass
class ModPack:
    id: str
    name: str
    version: str = ""
    author: str = ""
    description: str = ""
    attribution: str = ""
    made_with: str = ""
    updated: str = ""
    new_game: bool = False
    ai_art: str = ""
    ai_note: str = ""
    tags: List[str] = field(default_factory=list)
    changes: List[str] = field(default_factory=list)
    enabled: bool = False
    counts: dict = field(default_factory=dict)
    broken: str = ""
    logo: str = ""
    folder: Optional[Path] = None

    def logo_file(self) -> Optional[Path]:
        """The pack's logo picture, or None when it has none or it breaks the rules (then a fallback icon shows)."""
        if not self.logo or self.folder is None:
            return None
        return check_logo(self.folder, self.logo)

    def summary(self) -> str:
        """What the pack changes, as the Windows list shows it: "2 scripts, 1 setting"."""
        parts = []
        for key, one, many in (("scripts", "mods_script", "mods_scripts"), ("settings", "mods_setting", "mods_settings"),
                               ("levels", "mods_level", "mods_levels"), ("text", "mods_textline", "mods_textlines"),
                               ("files", "mods_file", "mods_files")):
            n = self.counts.get(key, 0)
            if n:
                parts.append(t(one) if n == 1 else t(many, n))
        return ", ".join(parts) if not self.broken else t("mods_broken")

    def details(self) -> str:
        lines = []
        head = self.name + (" " + self.version if self.version else "")
        if self.author:
            head += "  ·  " + t("mods_by", self.author)
        lines.append(head)
        if self.broken:
            lines.append(self.broken)
            return "\n".join(lines)
        if self.description:
            lines.append(self.description)
        if self.new_game:
            lines.append(t("mods_newgame"))
        lines.append("")
        lines.append(t({"yes": "mods_ai_yes", "no": "mods_ai_no"}.get(self.ai_art, "mods_ai_unknown")))
        if self.ai_note:
            lines.append(t("mods_ai_note", self.ai_note))
        if self.tags:
            lines.append(t("mods_tags", ", ".join(self.tags)))
        if self.attribution:
            lines += ["", t("mods_credits"), self.attribution]
        if self.changes:
            lines += ["", t("mods_changes")] + ["  " + c for c in self.changes]
        return "\n".join(lines)


LOGO_MAX_BYTES = 512 * 1024
LOGO_MIN_SIDE = 64
LOGO_MAX_SIDE = 512
LOGO_MAX_ASPECT = 1.25


def _logo_size(data: bytes):
    """("png" or "jpeg", width, height) read from the header, or None. Mirrors PackLogo in src/common/ModPacks.cs."""
    if data[:8] == b"\x89PNG\r\n\x1a\n" and len(data) >= 24 and data[12:16] == b"IHDR":
        w, h = struct.unpack(">II", data[16:24])
        return "png", w, h
    if data[:3] == b"\xff\xd8\xff":
        i = 2
        while i + 4 <= len(data):
            if data[i] != 0xFF:
                return None
            marker = data[i + 1]
            if marker == 0xFF:
                i += 1
                continue
            if marker in (0xD8, 0x01) or 0xD0 <= marker <= 0xD7:
                i += 2
                continue
            length = struct.unpack(">H", data[i + 2:i + 4])[0]
            if 0xC0 <= marker <= 0xCF and marker not in (0xC4, 0xC8, 0xCC):
                if i + 9 > len(data):
                    return None
                h, w = struct.unpack(">HH", data[i + 5:i + 9])
                return "jpeg", w, h
            if length < 2:
                return None
            i += 2 + length
    return None


def check_logo_bytes(data: bytes) -> str:
    """An empty string when the picture follows the logo rules, else why it doesn't."""
    if len(data) > LOGO_MAX_BYTES:
        return "the picture is larger than 512 KB"
    size = _logo_size(data)
    if size is None:
        return "the picture isn't a PNG or JPEG"
    _, w, h = size
    if min(w, h) < LOGO_MIN_SIDE or max(w, h) > LOGO_MAX_SIDE:
        return "the picture must be 64 to 512 pixels on each side"
    if max(w, h) > min(w, h) * LOGO_MAX_ASPECT:
        return "the picture must be square or nearly square"
    return ""


def check_logo(folder: Path, rel: str) -> Optional[Path]:
    """The logo's full path when rel is a safe relative path inside the pack to a picture that follows the rules."""
    rel = (rel or "").replace("\\", "/")
    parts = rel.split("/")
    if not rel or rel.startswith("/") or ":" in rel or any(p in ("", ".", "..") for p in parts):
        return None
    if Path(rel).suffix.lower() not in (".png", ".jpg", ".jpeg"):
        return None
    path = folder
    for part in parts:
        path = path / part
        if path.is_symlink():
            return None
    try:
        if not path.resolve().is_relative_to(folder.resolve()) or not path.is_file():
            return None
        with path.open("rb") as f:
            data = f.read(LOGO_MAX_BYTES + 1)
    except OSError:
        return None
    return path if not check_logo_bytes(data) else None


def _count(doc: dict, folder: Path) -> dict:
    settings = doc.get("settings") or []
    n_settings = sum(len(s.get("values", {})) or 1 for s in settings if isinstance(s, dict))
    return {
        "scripts": len(doc.get("scripts") or []),
        "settings": n_settings,
        "levels": len(doc.get("levels") or {}),
        "text": len(doc.get("text") or {}),
        "files": sum(1 for f in (folder / "files").rglob("*") if f.is_file()) if (folder / "files").is_dir() else 0,
    }


def _norm_ai(value) -> str:
    v = str(value or "").strip().lower()
    return "yes" if v in ("yes", "y", "true", "1") else "no" if v in ("no", "n", "false", "0") else ""


# What a file from someone else can raise: not JSON, nested too deeply, or a number where a list should be
_BAD_FILE = (OSError, ValueError, TypeError, AttributeError, RecursionError)


def read_pack(folder: Path) -> ModPack:
    try:
        return _read_pack(folder)
    except _BAD_FILE as e:
        return ModPack(id=folder.name, name=folder.name, broken=str(e))


def _read_pack(folder: Path) -> ModPack:
    doc = json.loads((folder / "modpack.json").read_text(encoding="utf-8-sig"))
    if not isinstance(doc, dict):
        raise ValueError("modpack.json is not an object")
    return ModPack(
        id=str(doc.get("id") or folder.name),
        name=str(doc.get("name") or folder.name),
        version=str(doc.get("version") or ""),
        author=str(doc.get("author") or ""),
        description=str(doc.get("description") or ""),
        attribution=str(doc.get("attribution") or ""),
        made_with=str(doc.get("made_with") or ""),
        updated=str(doc.get("updated") or ""),
        new_game=bool(doc.get("new_game")),
        ai_art=_norm_ai(doc.get("ai_art")),
        ai_note=str(doc.get("ai_note") or ""),
        tags=[str(x) for x in doc.get("tags") or []],
        changes=[str(x) for x in doc.get("changes") or []],
        counts=_count(doc, folder),
        logo=str(doc.get("logo") or ""),
        folder=folder,
    )


def add_built_in(game_folder: Path) -> None:
    """Puts the launcher's own packs, turned off, in the game's mods/ModPacks folder. Each one only once: a pack that the
    player edited or deleted stays that way, and an unedited one of an earlier launcher is updated. The list of the added ones is in the folder, so a new copy of the game gets them."""
    source = data.built_in_packs()
    if not source.is_dir():
        return
    folder = find_file(game_folder, "mods/ModPacks") or (find_file(game_folder, "mods") or game_folder / "mods") / "ModPacks"
    added_file = folder / ".built-in"
    try:
        _update_built_in(source, folder)
        added = added_file.read_text(encoding="utf-8").split() if added_file.exists() else []
        new = sorted(p.name for p in source.iterdir() if (p / "modpack.json").is_file() and p.name not in added)
        if not new:
            return
        folder.mkdir(parents=True, exist_ok=True)
        for name in new:
            if find_file(folder, name) is None:
                shutil.copytree(source / name, folder / name)
        added_file.write_text("\n".join(added + new) + "\n", encoding="utf-8")
    except OSError:
        pass                                  # a folder that can't be changed: the game works without them


def _update_built_in(source: Path, folder: Path) -> None:
    for new in source.glob("*/modpack.json"):
        old = find_file(folder, new.parent.name + "/modpack.json")
        if old is None:
            continue
        text = old.read_bytes().replace(b"\r\n", b"\n").rstrip()
        if hashlib.sha256(text).hexdigest().upper() in data.game_info()["oldPacks"]:
            old.write_bytes(new.read_bytes())


def list_packs(game_folder) -> List[ModPack]:
    """The game's mod packs: first in the saved order, then the rest by name."""
    if not game_folder:
        return []
    info = data.game_info()
    packs_dir = find_file(Path(game_folder), info["modPacks"])
    if packs_dir is None or not packs_dir.is_dir():
        return []
    packs = [read_pack(d) for d in sorted(packs_dir.iterdir(), key=lambda p: p.name.lower())
             if d.is_dir() and (d / "modpack.json").exists()]
    enabled, order = set(), []
    state = find_file(Path(game_folder), info["modState"])
    if state is not None:
        try:
            doc = json.loads(state.read_text(encoding="utf-8-sig"))
            enabled = {str(x) for x in doc.get("enabled") or []}
            order = [str(x) for x in doc.get("order") or []]
        except _BAD_FILE:
            pass
    for p in packs:
        p.enabled = p.id in enabled
    rank = {pid: i for i, pid in enumerate(order)}
    packs.sort(key=lambda p: (rank.get(p.id, len(rank)), p.name.lower()))
    return packs


def _mod_state_paths(game_folder: Path):
    info = data.game_info()
    state = find_file(game_folder, info["modState"]) or (game_folder / info["modState"])
    backup = state.with_name("modpacks.mp-backup.json")
    return state, backup


def suspend_mods(game_folder: Path) -> bool:
    """Temporarily disables all enabled mod packs in modpacks.json while keeping a backup so the player's
    mod selection is restored right after dcotemod clears applied files. Returns True if a backup was made."""
    if not game_folder:
        return False
    state, backup = _mod_state_paths(Path(game_folder))
    if not state.is_file():
        return False
    try:
        if not backup.exists():
            backup.write_bytes(state.read_bytes())
        doc = json.loads(state.read_text(encoding="utf-8-sig"))
        if not isinstance(doc, dict):
            doc = {}
        doc["enabled"] = []
        state.write_text(json.dumps(doc, indent=2) + "\n", encoding="utf-8")
        return True
    except _BAD_FILE:
        return False


def restore_mods(game_folder: Path) -> bool:
    """Restores modpacks.json from a multiplayer backup if one exists. Safe to call on startup for crash recovery."""
    if not game_folder:
        return False
    state, backup = _mod_state_paths(Path(game_folder))
    if not backup.is_file():
        return False
    try:
        backup.replace(state)
        return True
    except OSError:
        return False
