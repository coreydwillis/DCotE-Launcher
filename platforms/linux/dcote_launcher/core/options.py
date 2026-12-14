"""The game's own options, Bethesda/Call of Cthulhu/Options/Configuration.Data in the data folder: a header, the settings block
(invert mouse at 0x35, subtitles at 0x45) and one 17-byte record for each key binding. src/common/GameOptions.cs does the same
on Windows, and KeyBindings.swift on macOS.

A key is a pair: (True, DirectInput key code) or (False, mouse code), where 2 and 5 are the wheel and 6 to 9 the buttons."""
from pathlib import Path
from typing import Callable, Dict, Optional, Tuple

from .i18n import t
from .settings import replace_file

Key = Tuple[bool, int]
NO_KEY: Key = (True, 0)                       # the game never sees it as pressed
WHEEL_DOWN, WHEEL_UP, MOUSE_LEFT, MOUSE_RIGHT, MOUSE_MIDDLE, MOUSE_SIDE = ((False, n) for n in (2, 5, 6, 7, 8, 9))

# the 18 lines of the game's key menu, in its order. Some have two entries, for a press and for holding the key
ACTIONS = {"fwd": [400], "back": [401], "left": [402], "right": [403], "crouch": [410], "jump": [408], "sneak": [526, 596],
           "leanl": [416], "leanr": [417], "look": [595], "action": [418], "inv": [586], "heal": [585], "skip": [566],
           "aim": [411, 412], "fire": [413, 510], "reload": [424], "weapon": [605]}

ORIGINAL: Dict[str, Key] = {a: (True, k) for a, k in {
    "fwd": 0x11, "back": 0x2D, "left": 0x1E, "right": 0x20, "crouch": 0x2E, "jump": 0x39, "sneak": 0x2A, "leanl": 0x10, "leanr": 0x12,
    "look": 0x21, "action": 0x1F, "inv": 0x17, "heal": 0x23, "skip": 0x0E, "reload": 0x13, "weapon": 0x2C}.items()}
ORIGINAL.update(aim=MOUSE_RIGHT, fire=MOUSE_LEFT)
# WASD, F acts, Tab opens the inventory, X holsters, V looks around. New players start with it
MODERN: Dict[str, Key] = {**ORIGINAL, **{a: (True, k) for a, k in {"back": 0x1F, "action": 0x21, "look": 0x2F, "inv": 0x0F, "weapon": 0x2D}.items()}}

_NAMES = {0x01: "Esc", 0x0F: "Tab", 0x1C: "Enter", 0x1D: "Ctrl", 0x2A: "Shift", 0x36: "Right Shift", 0x38: "Alt", 0x3A: "Caps Lock",
          0x57: "F11", 0x58: "F12", 0x9C: "Num Enter", 0x9D: "Right Ctrl", 0xB8: "Right Alt", 0xC5: "Pause", 0xC7: "Home", 0xC8: "↑",
          0xC9: "Page Up", 0xCB: "←", 0xCD: "→", 0xCF: "End", 0xD0: "↓", 0xD1: "Page Down", 0xD2: "Insert", 0xD3: "Delete",
          0x37: "Num *", 0x4A: "Num -", 0x4E: "Num +", 0x53: "Num .", 0xB5: "Num /", 0x45: "Num Lock", 0x46: "Scroll Lock"}
_NAMES.update({code: "Num " + n for code, n in zip((0x52, 0x4F, 0x50, 0x51, 0x4B, 0x4C, 0x4D, 0x47, 0x48, 0x49), "0123456789")})
# what the US keyboard has for the keys that type a character
TYPING = dict(zip(list(range(0x02, 0x0E)) + list(range(0x10, 0x1C)) + list(range(0x1E, 0x2A)) + list(range(0x2B, 0x36)),
                  "1234567890-=" "QWERTYUIOP[]" "ASDFGHJKL;'`" "\\ZXCVBNM,./"))
TYPING[0x56] = "<"

# the Linux key codes that aren't the DirectInput code of the same key
_EVDEV = {96: 0x9C, 97: 0x9D, 98: 0xB5, 100: 0xB8, 102: 0xC7, 103: 0xC8, 104: 0xC9, 105: 0xCB, 106: 0xCD, 107: 0xCF, 108: 0xD0, 109: 0xD1,
          110: 0xD2, 111: 0xD3, 119: 0xC5}


def key_of(linux_code: int) -> Optional[Key]:
    """The game's key for a Linux key code (input-event-codes.h)."""
    code = linux_code if 1 <= linux_code <= 88 else _EVDEV.get(linux_code)
    return (True, code) if code else None


def key_name(key: Optional[Key], typed: Callable[[int], Optional[str]] = lambda _code: None) -> str:
    """typed: the character that a key types in the keyboard layout in use, if it has one"""
    if key is None or key == NO_KEY:
        return t("key_none")
    keyboard, code = key
    if not keyboard:
        names = {2: "key_wheel_down", 5: "key_wheel_up", 6: "key_mouse_l", 7: "key_mouse_r", 8: "key_mouse_m", 9: "key_mouse_4"}
        return t(names[code]) if code in names else t("key_mouse_axis", code)
    if code in (0x0E, 0x39):
        return t("key_backspace" if code == 0x0E else "key_space")
    if 0x3B <= code <= 0x44:
        return "F%d" % (code - 0x3A)
    if code in TYPING:
        return typed(code) or TYPING[code]
    return _NAMES.get(code) or "#%02X" % code


class GameOptions:
    INVERT, SUBTITLES, START, END, RECORD = 0x35, 0x45, 0x24, 0x59, 17

    def __init__(self, content: bytes):
        self.b = bytearray(content)
        if len(self.b) <= self.END or self._number(0) != len(self.b) or self._number(4) != 0x87654321:
            raise ValueError("not the game's options")
        self.records = self._find_records()
        if not self.records:
            raise ValueError("no key bindings")

    def _number(self, at: int) -> int:
        return int.from_bytes(self.b[at:at + 4], "little")

    def _put(self, at: int, value: int) -> None:
        self.b[at:at + 4] = value.to_bytes(4, "little")

    def _is_record(self, at: int) -> bool:
        return 8 <= at and at + self.RECORD <= len(self.b) and self.b[at + 4] <= 2 and 100 <= self._number(at + 13) < 2000 and self._number(at) < 256

    def _find_records(self):
        """Where the table starts depends on what else is saved before it."""
        known = {text for texts in ACTIONS.values() for text in texts}
        for start in range(8, len(self.b) - self.RECORD + 1):
            if not self._is_record(start) or self._number(start + 13) not in known:
                continue
            found, at = [], start
            while self._is_record(at):
                found.append(at)
                at += self.RECORD
            if sum(self._number(r + 13) in known for r in found) >= len(ACTIONS) // 2:
                return found
        return []

    @property
    def invert_mouse(self) -> bool:
        return self._number(self.INVERT) == 1

    @invert_mouse.setter
    def invert_mouse(self, on: bool):
        self._put(self.INVERT, int(on))

    @property
    def subtitles(self) -> Optional[bool]:
        """None when the game's settings block isn't where it should be: the game writes a marker before and after it."""
        return self._number(self.SUBTITLES) == 1 if self.b[self.START] == 0x2A and self.b[self.END] == 0x2A else None

    @subtitles.setter
    def subtitles(self, on: bool):
        if self.subtitles is not None:
            self._put(self.SUBTITLES, int(on))

    def __getitem__(self, action: str) -> Optional[Key]:
        for r in self.records:
            if self._number(r + 13) == ACTIONS[action][0]:
                return self.b[r + 4] == 1, self._number(r + 5)
        return None

    def __setitem__(self, action: str, key: Key):
        for r in self.records:
            if self._number(r + 13) in ACTIONS[action]:
                self.b[r + 4] = int(key[0])
                self._put(r + 5, key[1])

    def assign(self, key: Key, action: str) -> None:
        """Gives an action a key. An action that had it gets this action's old key."""
        old = self[action]
        if key != NO_KEY and old is not None:
            for other in ACTIONS:
                if other != action and self[other] == key:
                    self[other] = old
        self[action] = key

    def apply(self, layout: Dict[str, Key]) -> None:
        for action, key in layout.items():
            self[action] = key

    def has(self, layout: Dict[str, Key]) -> bool:
        return all(self[a] == k for a, k in layout.items())


def sample() -> bytes:
    """A file as the game writes it, for the demo, screenshots and tests."""
    b = bytearray(GameOptions.END + 1 + 8)
    b[GameOptions.START] = b[GameOptions.END] = 0x2A
    b[GameOptions.SUBTITLES] = 1
    entries = [(text, MODERN[action]) for action, texts in ACTIONS.items() for text in texts]
    for i, (text, (keyboard, code)) in enumerate(entries):
        b += i.to_bytes(4, "little") + bytes([keyboard]) + code.to_bytes(4, "little") + bytes(4) + text.to_bytes(4, "little")
    b[:8] = len(b).to_bytes(4, "little") + (0x87654321).to_bytes(4, "little")
    return bytes(b)


def load(path: Path) -> Optional[GameOptions]:
    try:
        return GameOptions(path.read_bytes())
    except (OSError, ValueError):
        return None


def change(path: Path, edit: Callable[[GameOptions], None]) -> Optional[GameOptions]:
    """The file is read again first, because the game may have written it."""
    options = GameOptions(path.read_bytes())
    before = bytes(options.b)
    edit(options)
    if options.b != before:
        replace_file(path, bytes(options.b))
    return options
