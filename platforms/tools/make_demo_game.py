"""Makes a stand-in game folder for screenshots and CI: a fake CoCMainWin32.exe that carries the code patterns the
fixes look for, fmodex.dll, and the five built-in mod packs. It holds no game files.

    python platforms/tools/make_demo_game.py <folder>
"""
import json
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def fake_exe() -> bytes:
    info = json.loads((ROOT / "platforms/shared/game.json").read_text(encoding="utf-8"))
    head = bytearray(0x200)
    head[0:2] = b"MZ"
    head[0x3C:0x40] = (0x80).to_bytes(4, "little")
    head[0x80:0x82] = b"PE"
    head[0x80 + 0x16] = 0x22                    # executable, Large Address Aware
    body = bytearray(b"\xCC" * 64)
    for patterns in info["signatures"].values():
        for pattern in patterns:
            body += bytes(0x90 if b == "??" else int(b, 16) for b in pattern.split()) + b"\xCC"
    return bytes(head) + bytes(body) + b"\xCC" * 64


def main(folder: str) -> None:
    game = Path(folder)
    if game.exists():
        shutil.rmtree(game)
    (game / "Engine").mkdir(parents=True)
    (game / "Engine" / "CoCMainWin32.exe").write_bytes(fake_exe())
    (game / "Engine" / "fmodex.dll").write_bytes(b"stand-in")
    shutil.copytree(ROOT / "payload" / "ModPacks", game / "mods" / "ModPacks")
    print(game)


if __name__ == "__main__":
    main(sys.argv[1])
