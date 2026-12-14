"""Copies the texts that the macOS launcher shares with the Windows launcher from src/common/Text.cs to
platforms/shared/strings.json, in every language. The texts of their own (mac_...) are edited in strings.json.

Usage: sync_strings.py [--check]   --check: change nothing, and fail when a text is missing or out of date"""
import json, pathlib, re, sys

root = pathlib.Path(__file__).resolve().parents[2]
target = root / "platforms/shared/strings.json"
languages = ["de", "en", "es", "fr", "ja", "cs"]   # the order in Text.cs
# the macOS and Linux launchers say something else here
own = {"chk_sig", "hero_launcher", "info_tested", "info_untested"}

windows = {}
for m in re.finditer(r'\{ "(\w+)", new\[\] \{(.*?)\} \}', (root / "src/common/Text.cs").read_text(encoding="utf-8"), re.S):
    windows[m[1]] = [json.loads(f'"{x}"') for x in re.findall(r'"((?:[^"\\]|\\.)*)"', m[2])]

old = target.read_text(encoding="utf-8")
data = json.loads(old)
code = "".join(f.read_text(encoding="utf-8") for f in (root / "platforms/macos/Sources").rglob("*.swift"))
used = set(re.findall(r'"([a-z]+_\w+)"', code))
used |= {k for k in windows if k.startswith(("act_", "cheat_"))} | {k for k in data["en"] if k.startswith("runner_")}
missing = []
for key in sorted(used | set(data["en"])):
    if key in windows and key not in own:
        for language, text in zip(languages, windows[key]):
            if language == "en" or key in used:
                data.setdefault(language, {})[key] = text
    elif key in used and key in data["en"]:
        missing += [f"{language}: {key}" for language in languages if key not in data.get(language, {})]
    elif key in used and key.startswith(("mac_", "setup_", "game_")):
        missing.append(f"en: {key}")
order = {"_about": data["_about"]} | {l: dict(sorted(data.get(l, {}).items())) for l in ["en"] + [l for l in languages if l != "en"]}
new = json.dumps(order, ensure_ascii=False, indent=2) + "\n"
if missing:
    print("missing in strings.json:\n  " + "\n  ".join(missing))
if "--check" in sys.argv:
    if new != old:
        print("strings.json is out of date: run platforms/tools/sync_strings.py")
    sys.exit(bool(missing) or new != old)
target.write_text(new, encoding="utf-8", newline="\n")
sys.exit(bool(missing))
