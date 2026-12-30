"""Dependency-free Linux joystick (/dev/input/js*) detection and polling for launcher navigation."""
from __future__ import annotations

import os
import select
import struct
from pathlib import Path

JS_EVENT_FMT = "<IhBB"
JS_EVENT_SIZE = struct.calcsize(JS_EVENT_FMT)
JS_EVENT_BUTTON = 0x01
JS_EVENT_AXIS = 0x02
JS_EVENT_INIT = 0x80

# Standard Xbox / SDL / PlayStation kernel jsdev mapping
BTN_A = 0
BTN_B = 1
BTN_LB = 4
BTN_RB = 5
BTN_START = 7

AXIS_LX = 0
AXIS_LY = 1
AXIS_DPAD_X = 6
AXIS_DPAD_Y = 7


def read_device_name(js_path: Path) -> str:
    """Return the human-readable device name from sysfs, falling back to the device filename."""
    sys_name = Path("/sys/class/input") / js_path.name / "device" / "name"
    try:
        name = sys_name.read_text(encoding="utf-8", errors="ignore").strip()
        if name:
            return name
    except OSError:
        pass
    return f"Controller ({js_path.name})"


def parse_event(raw: bytes) -> tuple[int, int, int] | None:
    """Decode a single struct js_event into (etype, number, value)."""
    if len(raw) != JS_EVENT_SIZE:
        return None
    _time_ms, value, etype, number = struct.unpack(JS_EVENT_FMT, raw)
    return (etype & ~JS_EVENT_INIT, number, value)


class ControllerMonitor:
    """Non-blocking reader for the first available /dev/input/js* device."""

    def __init__(self) -> None:
        self._fd: int | None = None
        self._path: Path | None = None
        self.device_name: str = ""
        self.buttons: set[str] = set()
        self.lx: float = 0.0
        self.ly: float = 0.0
        self.dpad_x: int = 0
        self.dpad_y: int = 0
        self._repeat_dir: str = ""
        self._repeat_at: float = 0.0

    @property
    def connected(self) -> bool:
        return self._fd is not None

    def _close(self) -> None:
        if self._fd is not None:
            try:
                os.close(self._fd)
            except OSError:
                pass
        self._fd = None
        self._path = None
        self.device_name = ""
        self.buttons.clear()
        self.lx = self.ly = 0.0
        self.dpad_x = self.dpad_y = 0
        self._repeat_dir = ""
        self._repeat_at = 0.0

    def close(self) -> None:
        self._close()

    def _try_open(self) -> None:
        input_dir = Path("/dev/input")
        if not input_dir.is_dir():
            return
        for candidate in sorted(input_dir.glob("js*")):
            try:
                fd = os.open(str(candidate), os.O_RDONLY | os.O_NONBLOCK)
            except OSError:
                continue
            self._fd = fd
            self._path = candidate
            self.device_name = read_device_name(candidate)
            return

    def _active_direction(self) -> str:
        if self.dpad_y < 0 or self.ly < -0.45:
            return "Up"
        if self.dpad_y > 0 or self.ly > 0.45:
            return "Down"
        if self.dpad_x < 0 or self.lx < -0.45:
            return "Left"
        if self.dpad_x > 0 or self.lx > 0.45:
            return "Right"
        return ""

    def poll(self) -> list[str]:
        """Drain pending events and return newly pressed or repeated logical button names."""
        import time

        if self._fd is None:
            self._try_open()
            if self._fd is None:
                return []

        pressed: list[str] = []
        assert self._fd is not None
        try:
            while True:
                ready, _, _ = select.select([self._fd], [], [], 0)
                if not ready:
                    break
                raw = os.read(self._fd, JS_EVENT_SIZE)
                if not raw:
                    self._close()
                    return []
                ev = parse_event(raw)
                if not ev:
                    continue
                etype, num, val = ev
                if etype == JS_EVENT_BUTTON:
                    name = {BTN_A: "A", BTN_B: "B", BTN_LB: "LB", BTN_RB: "RB", BTN_START: "Start"}.get(num)
                    if name:
                        if val:
                            if name not in self.buttons:
                                pressed.append(name)
                            self.buttons.add(name)
                        else:
                            self.buttons.discard(name)
                elif etype == JS_EVENT_AXIS:
                    if num == AXIS_LX:
                        self.lx = val / 32767.0
                    elif num == AXIS_LY:
                        self.ly = val / 32767.0
                    elif num == AXIS_DPAD_X:
                        self.dpad_x = -1 if val < -16000 else (1 if val > 16000 else 0)
                    elif num == AXIS_DPAD_Y:
                        self.dpad_y = -1 if val < -16000 else (1 if val > 16000 else 0)
        except BlockingIOError:
            pass
        except OSError:
            self._close()
            return []

        direction = self._active_direction()
        now = time.monotonic()
        if direction != self._repeat_dir:
            self._repeat_dir = direction
            if direction:
                pressed.append(direction)
                self._repeat_at = now + 0.38
        elif direction and now >= self._repeat_at:
            pressed.append(direction)
            self._repeat_at = now + 0.14
        return pressed
