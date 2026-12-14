"""The launcher's texts, from strings.json, in the language of the computer or the one the player chose."""
import os

from . import data

LANGUAGES = [("en", "English"), ("de", "Deutsch"), ("es", "Español"), ("fr", "Français"), ("ja", "日本語"), ("cs", "Čeština")]
_language = "en"


def choose(language=None) -> None:
    """None: the language of the computer"""
    global _language
    codes = [c for c, _ in LANGUAGES]
    if language in codes:
        _language = language
        return
    wanted = ":".join(os.environ.get(v, "") for v in ("LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG")).split(":")
    _language = next((w[:2] for w in wanted if w[:2] in codes), "en")


def t(key: str, *args) -> str:
    """The text of a key. Texts of the macOS launcher (mac_...) that don't fit Linux have a linux_... text."""
    texts = data.load("strings.json")
    names = ["linux_" + key[4:], key] if key.startswith("mac_") else [key]
    text = next((texts[lang][n] for n in names for lang in (_language, "en") if n in texts[lang]), key)
    return text.format(*args) if args else text
