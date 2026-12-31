"""Checks that the macOS and Linux launchers have the settings of the Windows launcher, with the same defaults.
platforms/shared/windows_settings.json says what each Windows setting is there, or why there is none. A new Windows setting
fails this check until it is on that list."""
import json, pathlib, re, sys

root = pathlib.Path(__file__).resolve().parents[2]
text = lambda path: (root / path).read_text(encoding="utf-8-sig")
shared = {k: v for k, v in json.loads(text("platforms/shared/settings.json")).items() if k != "_about"}
windows = json.loads(text("platforms/shared/windows_settings.json"))
problems = []

# the settings of CoCHD.ini, with the values that the launcher ships, and those that the launcher reads or writes
shipped, section = {}, ""
for line in text("payload/Engine/scripts/CoCHD.ini").splitlines():
    if m := re.match(r"\[(\w+)\]", line):
        section = m[1]
    elif m := re.match(r"(\w+)\s*=\s*([^;]*)", line):
        shipped[f"{section}.{m[1]}"] = m[2].strip()
code = text("src/common/PatchSettings.cs")
used = {f"{s}.{k}" for s, k in re.findall(r'(?:hd\.(?:Get|Set)|Int|Bool|Double)\((?:hd,\s*)?"(\w+)",\s*"(\w+)"', code)}
used |= {f"Accessibility.{k}" for k in re.findall(r'Percent\(hd, "(\w+)"', code)}

lists = ["same", "missing", "not_needed", "file_only"]
listed = [key for name in lists for key in windows[name]]
for key in sorted((used | set(shipped)) - set(listed)):
    problems.append(f"{key} of the Windows version is not in windows_settings.json")
for key in sorted(set(listed) - used - set(shipped)):
    problems.append(f"{key} in windows_settings.json is no Windows setting")
for key in sorted({key for key in listed if listed.count(key) > 1}):
    problems.append(f"{key} is in windows_settings.json twice")
for key in sorted(set(windows["file_only"]) & used):
    problems.append(f"{key} is an option of the Windows launcher, not only of the file")

for key, (name, *factor) in windows["same"].items():
    if name not in shared:
        problems.append(f"{key}: {name} is not in settings.json")
    elif factor and key in shipped and round(float(shipped[key]) * factor[0]) != shared[name][2]:
        problems.append(f"{key} is {shipped[key]} in CoCHD.ini, but {name} is {shared[name][2]} in settings.json")
for key, name in windows["elsewhere"].items():
    if name not in shared:
        problems.append(f"{key}: {name} is not in settings.json")

# both launchers show every setting, apart from the effects that need Metal
metal = {"global_illumination", "ambient_occlusion", "contact_shadows", "sharp_character_shadows", "bloom", "tone_mapping", "hdr"}
mac = "".join(f.read_text(encoding="utf-8") for f in (root / "platforms/macos/Sources").rglob("*.swift"))
linux = "".join(f.read_text(encoding="utf-8") for f in (root / "platforms/linux/dcote_launcher").rglob("*.py"))
for name in shared:
    if f'"{name}"' not in mac and not re.search(rf"case (\w+, )*{name}\b", mac):
        problems.append(f"the macOS launcher has no {name}")
    if f'"{name}"' not in linux and f'"{name.removeprefix("cheat_")}"' not in linux and name not in metal:
        problems.append(f"the Linux launcher has no {name}")

print("\n".join(problems) or f"{len(windows['same']) + len(windows['elsewhere'])} Windows settings are the same on macOS and Linux")
sys.exit(bool(problems))
