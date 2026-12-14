"""Finds and reads the data shared with the macOS launcher: platforms/shared/*.json."""
import json
import os
from functools import lru_cache
from pathlib import Path


def shared_dir() -> Path:
    """The folder with strings.json, game.json and product.json.

    DCOTE_SHARED wins (tests); then the installed copy next to the package (data/shared); then the repository's
    platforms/shared when running from a checkout.
    """
    env = os.environ.get("DCOTE_SHARED")
    if env:
        return Path(env)
    here = Path(__file__).resolve().parent.parent
    for candidate in (here / "data" / "shared", here.parent.parent / "shared"):
        if (candidate / "strings.json").is_file():
            return candidate
    raise FileNotFoundError("The launcher's shared data (strings.json, game.json) was not found.")


def built_in_packs() -> Path:
    """The mod packs that come with the launcher: in the installed shared data, or the repository's payload/mods."""
    bundled = shared_dir() / "ModPacks"
    return bundled if bundled.is_dir() else shared_dir().parent.parent / "payload/mods/ModPacks"


@lru_cache(maxsize=None)
def load(name: str) -> dict:
    with open(shared_dir() / name, encoding="utf-8") as f:
        return json.load(f)


def product() -> dict:
    return load("product.json")


def game_info() -> dict:
    return load("game.json")
