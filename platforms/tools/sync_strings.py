"""Copies the texts that the macOS and Linux launchers share with the Windows launcher from src/common/Text.cs to
platforms/shared/strings.json, in every language, and removes those that nothing uses. The texts of their own are edited in
strings.json: mac_..., and linux_... where Linux needs another text than macOS.

Usage: sync_strings.py [--check]   --check: change nothing, and fail when a text is missing or out of date"""
import json, pathlib, re, sys

root = pathlib.Path(__file__).resolve().parents[2]
target = root / "platforms/shared/strings.json"
languages = ["de", "en", "es", "fr", "ja", "cs"]   # the order in Text.cs
# the macOS and Linux launchers say something else here
own = {"chk_sig"}

windows = {}
for m in re.finditer(r'\{ "(\w+)", new\[\] \{(.*?)\} \}', (root / "src/common/Text.cs").read_text(encoding="utf-8"), re.S):
    windows[m[1]] = [json.loads(f'"{x}"') for x in re.findall(r'"((?:[^"\\]|\\.)*)"', m[2])]

old = target.read_text(encoding="utf-8")
data = json.loads(old)
code = "".join(f.read_text(encoding="utf-8") for folder, kind in (("macos/Sources", "*.swift"), ("linux/dcote_launcher", "*.py"))
               for f in (root / "platforms" / folder).rglob(kind))
used = set(re.findall(r'"([a-z]+_\w+)"', code))
used |= {k for k in windows if k.startswith(("act_", "cheat_"))} | {k for k in data["en"] if k.startswith(("runner_", "linux_"))}
missing = []
for language in languages:
    data[language] = {k: v for k, v in data.get(language, {}).items() if k in used}
for key in sorted(used):
    if key in windows and key not in own:
        for language, text in zip(languages, windows[key]):
            data[language][key] = text
    elif key in data["en"]:
        missing += [f"{language}: {key}" for language in languages if key not in data.get(language, {})]
    elif key.startswith(("mac_", "linux_", "setup_")):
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
