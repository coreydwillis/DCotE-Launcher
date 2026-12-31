"""Tests for the Linux launcher's platform-neutral code. Runs anywhere: python -m unittest discover platforms/linux/tests

Set DCOTE_GAME to a real game folder to also check the tested GOG build.
"""
import json
import os
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
REPO = HERE.parent.parent.parent

from dcote_launcher.core import config, data, dub, game, i18n, modpacks, options, selfupdate, settings, tools  # noqa: E402

SIGS = [bytes.fromhex(s.replace("??", "90").replace(" ", "")) for s in (
    "8B 4C 24 18 BF 01 00 00 00 C7",
    "6A 08 E8 ?? ?? ?? ?? 8B C8 E8 ?? ?? ?? ?? D8 0D ?? ?? ?? ?? D9 5C 24 08",
    "DB 44 24 50 7D 06 D8 05 ?? ?? ?? ?? D8 0D",
)]


def fake_exe(signatures=True, laa=False) -> bytes:
    """A minimal PE header followed by the code signatures the fixes need."""
    head = bytearray(0x200)
    head[0:2] = b"MZ"
    head[0x3C:0x40] = (0x80).to_bytes(4, "little")
    head[0x80:0x82] = b"PE"
    head[0x80 + 0x16] = 0x02 | (0x20 if laa else 0)
    body = b"\xCC" * 64 + (b"\xCC".join(SIGS) if signatures else b"") + b"\xCC" * 64
    return bytes(head) + body


def make_game(folder: Path, signatures=True, laa=False, engine="Engine") -> Path:
    (folder / engine).mkdir(parents=True)
    (folder / engine / "CoCMainWin32.exe").write_bytes(fake_exe(signatures, laa))
    (folder / engine / "fmodex.dll").write_bytes(b"x")
    return folder


def old_fast_pack(text):
    for new, old in (("1.2", "1.1"), ("1180.0", "2950.0"), ("1600.0", "4000.0"),
                     ("run, climb and lean-strafe speeds to five times the original values, and the jump and Deep One jump speeds to two times.",
                      "run, jump, climb, lean-strafe and Deep One jump speeds to five times the original values.")):
        text = text.replace(new, old)
    return text


class GameCheckTests(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_compatible_untested_build(self):
        c = game.check(make_game(self.tmp / "g"))
        self.assertTrue(c.ok, c.problems)
        self.assertFalse(c.tested)
        self.assertIn("unknown build", c.version)

    def test_missing_signatures(self):
        c = game.check(make_game(self.tmp / "g", signatures=False))
        self.assertFalse(c.ok)
        self.assertEqual(2, len(c.problems))

    def test_missing_folder_and_exe(self):
        self.assertFalse(game.check(self.tmp / "nothing").ok)
        (self.tmp / "empty").mkdir()
        self.assertIn("is missing", game.check(self.tmp / "empty").problems[0])

    def test_large_address_aware_does_not_change_the_hash(self):
        plain, laa = fake_exe(), fake_exe(laa=True)
        self.assertNotEqual(plain, laa)
        self.assertTrue(game.is_large_address_aware(laa))
        self.assertFalse(game.is_large_address_aware(plain))
        self.assertEqual(game.normalized_sha1(plain), game.normalized_sha1(laa))

    def test_names_match_without_case(self):
        c = game.check(make_game(self.tmp / "g", engine="ENGINE"))
        self.assertTrue(c.ok, c.problems)

    def test_pattern_search(self):
        self.assertEqual(3, game.find_pattern(b"\x00\x01\x02\xAA\xBB\xCC", [0xAA, None, 0xCC]))
        self.assertEqual(-1, game.find_pattern(b"\xAA\xBB", [0xAA, None, 0xCC]))

    @unittest.skipUnless(os.environ.get("DCOTE_GAME"), "set DCOTE_GAME to a game folder")
    def test_real_game(self):
        c = game.check(os.environ["DCOTE_GAME"])
        self.assertTrue(c.ok, c.problems)
        self.assertTrue(c.tested, c.version)


class SearchTests(unittest.TestCase):
    def setUp(self):
        self.home = Path(tempfile.mkdtemp())

    def tearDown(self):
        shutil.rmtree(self.home, ignore_errors=True)

    def test_finds_games_in_runner_folders(self):
        make_game(self.home / "Games/cthulhu/drive_c/GOG Games/Call of Cthulhu - DCotE")
        make_game(self.home / ".wine/drive_c/Program Files (x86)/GOG Galaxy/Games/Call of Cthulhu - DCotE", signatures=False)
        make_game(self.home / ".wine/drive_c/windows/Call of Cthulhu")          # skipped folder
        found = game.search("linux", self.home)
        self.assertEqual(["lutris", "wine"], [f.runner for f in found])
        self.assertTrue(found[0].check.ok)          # usable copies come first
        self.assertFalse(found[1].check.ok)

    def test_heroic_installed_list(self):
        target = make_game(self.home / "somewhere/else/CoC")
        heroic = self.home / ".config/heroic/gog_store"
        heroic.mkdir(parents=True)
        (heroic / "installed.json").write_text(json.dumps({"installed": [{"appName": "1", "install_path": str(target)}]}))
        found = game.search("linux", self.home)
        self.assertEqual([("heroic", target)], [(f.runner, f.folder) for f in found])

    def test_macos_bottles(self):
        make_game(self.home / "Library/Application Support/CrossOver/Bottles/Games/drive_c/GOG Games/CoC")
        found = game.search("macos", self.home)
        self.assertEqual(["crossover"], [f.runner for f in found])

    def test_folder_from_the_file_chooser(self):
        """A Flatpak gets only the folder that was chosen: Engine alone isn't the game"""
        docs = self.home / "doc"
        whole, engine = make_game(docs / "1a2b/CoC"), make_game(docs / "3c4d") / "Engine"
        before = os.environ.get("XDG_RUNTIME_DIR")
        os.environ["XDG_RUNTIME_DIR"] = str(self.home)
        try:
            self.assertEqual(whole, game.game_folder(whole))
            self.assertEqual(whole, game.game_folder(whole / "Engine"))
            self.assertEqual(engine, game.game_folder(engine))
        finally:
            if before is None:
                del os.environ["XDG_RUNTIME_DIR"]
            else:
                os.environ["XDG_RUNTIME_DIR"] = before
        self.assertEqual(str(whole), game.real_path(whole))

    def test_nothing_found(self):
        self.assertEqual([], game.search("linux", self.home))


class ModPackTests(unittest.TestCase):
    def setUp(self):
        self.game = Path(tempfile.mkdtemp())
        (self.game / "mods/ModPacks").mkdir(parents=True)

    def tearDown(self):
        shutil.rmtree(self.game, ignore_errors=True)

    def test_built_in_packs(self):
        self.assertEqual([], modpacks.list_packs(self.game))
        snail, fast = "dcote-launcher-snail-mail", "dcote-launcher-fast-as-fuck"
        own = self.game / "mods/ModPacks" / snail / "modpack.json"
        own.parent.mkdir()
        own.write_text(json.dumps({"id": snail, "name": "Edited"}))
        modpacks.add_built_in(self.game)
        packs = modpacks.list_packs(self.game)
        self.assertEqual([snail, fast], [p.id for p in packs])
        self.assertEqual([False, False], [p.enabled for p in packs])
        self.assertEqual("Edited", packs[0].name)                 # the player's copy stays
        self.assertEqual(7, packs[1].counts["settings"])
        there = self.game / "mods/ModPacks" / fast / "modpack.json"
        new = there.read_text()
        self.assertIn('"Player/MoveSpeedJump": "1180.0"', new)
        there.write_text(old_fast_pack(new))                     # the one of 0.5.1
        modpacks.add_built_in(self.game)
        self.assertEqual(new, there.read_text())
        there.write_text(old_fast_pack(new).replace("2800.0", "2000.0"))
        modpacks.add_built_in(self.game)
        self.assertIn("2000.0", there.read_text())               # edited
        shutil.rmtree(self.game / "mods/ModPacks" / fast)
        modpacks.add_built_in(self.game)
        self.assertEqual([snail], [p.id for p in modpacks.list_packs(self.game)])      # a deleted one doesn't come back

    def test_built_in_packs_without_a_mods_folder(self):
        shutil.rmtree(self.game / "mods")
        modpacks.add_built_in(self.game)
        self.assertEqual(2, len(modpacks.list_packs(self.game)))

    def test_saved_order_and_enabled(self):
        for pack_id in ("god-mode", "all-weapons"):
            folder = self.game / "mods/ModPacks" / pack_id
            folder.mkdir()
            (folder / "modpack.json").write_text(json.dumps({"id": pack_id, "name": pack_id}))
        (self.game / "mods/ModPacks/modpacks.json").write_text(json.dumps({"format": 2, "enabled": ["god-mode"], "order": ["god-mode", "all-weapons"]}))
        packs = modpacks.list_packs(self.game)
        self.assertEqual(["god-mode", "all-weapons"], [p.id for p in packs[:2]])
        self.assertTrue(packs[0].enabled)
        self.assertFalse(packs[1].enabled)

    def test_broken_pack(self):
        bad = self.game / "mods/ModPacks/bad"
        bad.mkdir()
        (bad / "modpack.json").write_text("{ not json")
        p = next(p for p in modpacks.list_packs(self.game) if p.id == "bad")
        self.assertEqual("can't be read", p.summary())

    def test_wrong_kinds_of_values(self):
        """A pack from someone else can't keep the launcher from starting."""
        packs = self.game / "mods/ModPacks"
        for i, text in enumerate(['{"tags": 5}', '{"settings": 1}', '{"settings": [{"values": 3}]}', '{"levels": 7}', "[" * 100000, "[]", "\ufeff5"]):
            (packs / f"odd{i}").mkdir()
            (packs / f"odd{i}" / "modpack.json").write_text(text, encoding="utf-8")
        (packs / "modpacks.json").write_text('{"enabled": 1, "order": 2}')
        odd = [p for p in modpacks.list_packs(self.game) if p.id.startswith("odd")]
        self.assertEqual(7, len(odd))
        self.assertTrue(all(p.broken for p in odd))

    def test_no_game(self):
        self.assertEqual([], modpacks.list_packs(None))

    def test_logo_rules(self):
        import struct
        import zlib

        def png(w, h):
            ihdr = struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)
            return b"\x89PNG\r\n\x1a\n" + struct.pack(">I", 13) + b"IHDR" + ihdr + struct.pack(">I", zlib.crc32(b"IHDR" + ihdr))

        folder = self.game / "mods/ModPacks/more-ammo"
        folder.mkdir()
        for name, data in (("good.png", png(128, 128)), ("near.png", png(128, 110)), ("wide.png", png(256, 64)),
                           ("small.png", png(32, 32)), ("fake.png", b"GIF89a" + b"\0" * 40)):
            (folder / name).write_bytes(data)
        self.assertIsNotNone(modpacks.check_logo(folder, "good.png"))
        self.assertIsNotNone(modpacks.check_logo(folder, "near.png"))
        for rel in ("wide.png", "small.png", "fake.png", "missing.png", "../more-ammo/good.png", "/etc/good.png", "modpack.json"):
            self.assertIsNone(modpacks.check_logo(folder, rel), rel)
        self.assertIn("512 KB", modpacks.check_logo_bytes(png(128, 128) + b"\0" * (513 * 1024)))


class SettingsTests(unittest.TestCase):
    """The same as testSettings... of the macOS launcher: both write the file that the game reads."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_read_as_the_game_reads_them(self):
        s = settings.Settings("# vsync=0\nframe_rate=120\nwindowed=7\nbloom=x\nsubtitle_color=-1\nunknown=3\n")
        self.assertEqual((120, 0, 0, -1, 1), tuple(s[k] for k in ("frame_rate", "windowed", "bloom", "subtitle_color", "vsync")))

    def test_other_lines_stay(self):
        text = settings.changed_text("# by hand\r\nframe_rate=60\nfuture=9\nframe_rate=90\n", {"frame_rate": 999, "bloom": 1})
        self.assertEqual("# by hand\nframe_rate=240\nfuture=9\nbloom=1\n", text)

    def test_file(self):
        file = self.tmp / "new/Enhancements.cfg"
        self.assertEqual(60, settings.load(file)["frame_rate"])
        self.assertEqual(90, settings.change(file, {"frame_rate": 90})["frame_rate"])
        self.assertEqual(1, settings.change(file, {"windowed": 1})["windowed"])
        self.assertEqual("frame_rate=90\nwindowed=1\n", file.read_text())
        self.assertEqual(["Enhancements.cfg"], [f.name for f in file.parent.iterdir()])

    def test_defaults_are_in_range(self):
        for key in settings.keys():
            low, high, default = settings.limits(key)
            self.assertTrue(low <= default <= high, key)

    def test_every_setting_on_a_page_exists(self):
        import re
        source = (HERE.parent / "dcote_launcher/ui/pages.py").read_text(encoding="utf-8")
        used = set(re.findall(r'rows\.(?:choice|switch|slider)\(\s*"(\w+)"', source)) | set(re.findall(r'settings\["(\w+)"\]', source))
        self.assertGreater(len(used), 25)
        self.assertEqual(set(), used - set(settings.keys()) - {"cheat_"})


class OptionsTests(unittest.TestCase):
    def test_key_bindings(self):
        o = options.GameOptions(options.sample())
        self.assertTrue(o.has(options.MODERN) and o.subtitles and not o.invert_mouse)
        self.assertEqual("F", options.key_name(o["action"]))
        self.assertEqual("Ä", options.key_name((True, 0x28), lambda code: "Ä" if code == 0x28 else None))
        o.assign((True, 0x21), "jump")                          # F was Action, which gets the space bar
        self.assertEqual(((True, 0x21), (True, 0x39)), (o["jump"], o["action"]))
        o.assign(options.NO_KEY, "jump")
        self.assertEqual(t_none := i18n.t("key_none"), options.key_name(o["jump"]), t_none)
        o.invert_mouse, o.subtitles = True, False
        again = options.GameOptions(bytes(o.b))
        self.assertTrue(again.invert_mouse and again.subtitles is False)
        o.apply(options.ORIGINAL)
        self.assertTrue(o.has(options.ORIGINAL))

    def test_not_the_options(self):
        for content in (b"", b"x" * 200, options.sample()[:-1]):
            with self.assertRaises(ValueError):
                options.GameOptions(content)

    def test_linux_keys(self):
        self.assertEqual((True, 0x11), options.key_of(17))       # W
        self.assertEqual((True, 0xC8), options.key_of(103))      # arrow up
        self.assertEqual((True, 0x9D), options.key_of(97))       # right Ctrl
        self.assertIsNone(options.key_of(240))


class DubTests(unittest.TestCase):
    """The Czech dub, with made-up files: the same cases as tests/czech_dub_test.ps1"""
    GOOD = {"Pc Sound/Voice/GLOBAL/000001.ogg": b"OggS one", "pc sound/voice/01_house/000002.ogg": b"OggS two"}

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.game = make_game(self.tmp / "game")
        self.voices = self.game / "mods/.VoicePacks/Czech/Pc Sound/Voice"

    def tearDown(self):
        shutil.rmtree(self.tmp, ignore_errors=True)

    def add(self, files, job=None):
        import zipfile
        file = self.tmp / "dub.zip"
        with zipfile.ZipFile(file, "w") as z:
            for name, content in files.items():
                z.writestr(name, content)
        return dub.add(self.game, file, job or tools.Job())

    def test_zip(self):
        self.assertFalse(self.add({"Pc Sound/Music/a.ogg": b"OggS"}))
        self.assertFalse(dub.available(self.game))
        self.assertTrue(self.add({**self.GOOD, "Pc Sound/Voice/GLOBAL/run.exe": b"MZ", "Pc Sound/Voice/../../../evil.ogg": b"OggS"}))
        self.assertTrue(dub.available(self.game))
        self.assertEqual(b"OggS one", (self.voices / "GLOBAL/000001.ogg").read_bytes())
        self.assertTrue((self.voices / "01_house/000002.ogg").exists())      # in the same Voice folder
        self.assertEqual([], [f for f in self.tmp.rglob("*") if f.name in ("run.exe", "evil.ogg")])

    def test_old_one_stays(self):
        self.assertTrue(self.add(self.GOOD))
        with self.assertRaises(tools.LauncherError):
            self.add({**self.GOOD, "Pc Sound/Voice/GLOBAL/000003.ogg": b"not a sound"})
        job = tools.Job()
        job.cancel()
        with self.assertRaises(tools.Cancelled):
            self.add(self.GOOD, job)
        (self.tmp / "dub.zip").write_bytes(b"no zip")
        with self.assertRaises(tools.LauncherError):
            dub.add(self.game, self.tmp / "dub.zip", tools.Job())
        self.assertTrue((self.voices / "GLOBAL/000001.ogg").exists())
        self.assertEqual(["Czech"], [f.name for f in (self.game / "mods/.VoicePacks").iterdir()])

    def test_folder(self):
        self.assertTrue(self.add(self.GOOD))
        for name in ("GLOBAL/000009.ogg", "01_HOUSE/000002.ogg"):
            file = self.tmp / "folder/Voice" / name
            file.parent.mkdir(parents=True)
            file.write_bytes(b"OggS new")
        self.assertTrue(dub.add(self.game, self.tmp / "folder", tools.Job()))
        self.assertTrue((self.voices / "GLOBAL/000009.ogg").exists())
        self.assertFalse((self.voices / "GLOBAL/000001.ogg").exists())


@unittest.skipIf(os.name == "nt", "needs sh")
class ToolTests(unittest.TestCase):
    """The programs, as scripts that answer as the real ones do"""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        os.environ["DCOTE_HELPERS"] = str(self.tmp / "helpers")

    def tearDown(self):
        del os.environ["DCOTE_HELPERS"]
        shutil.rmtree(self.tmp, ignore_errors=True)

    def program(self, path: Path, script: str):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text("#!/bin/sh\n" + script)
        path.chmod(0o755)

    def test_prepare(self):
        self.assertFalse(tools.included(tools.recomp()))
        self.program(tools.recomp(), '[ "$1" = --prepare ] || exit 9\necho progress 0.5; echo progress 1; echo ready\n')
        self.assertTrue(tools.included(tools.recomp()))
        seen = []
        tools.prepare(self.tmp, tools.Job(seen.append))
        self.assertEqual(1.0, seen[-1])
        self.program(tools.recomp(), "echo progress 0.1; echo 'error No space left'; exit 1\n")
        with self.assertRaisesRegex(tools.LauncherError, "^No space left$"):
            tools.prepare(self.tmp, tools.Job())

    def test_cancel(self):
        import threading
        import time
        self.program(tools.recomp(), "echo progress 0.1; exec sleep 30\n")
        job = tools.Job(lambda _part: threading.Thread(target=job.cancel).start())
        began = time.monotonic()
        with self.assertRaises(tools.Cancelled):
            tools.prepare(self.tmp, job)
        self.assertLess(time.monotonic() - began, 10)

    def test_failure(self):
        os.environ["XDG_DATA_HOME"] = str(self.tmp / "data")
        self.addCleanup(os.environ.pop, "XDG_DATA_HOME")
        log = tools.data_folder() / "game.log"
        log.parent.mkdir(parents=True)
        for status, text, reason in (
                (0, "[d3d9] 1280x800, full screen\n[crt] exit(0) from 0x1\n", None),
                (3, "[d3d9] 1280x800, full screen\n[crt] exit(3) from 0x1\n", None),
                (0, '[user32] MessageBox "Error": no graphics\n[crt] exit(0) from 0x1\n', "no graphics"),
                (-6, "[rt] fatal: The game needs a graphics driver\n", "The game needs a graphics driver"),
                (-11, "[d3d9] 1280x800, full screen\n\n[rt] signal 11 at host address 0x0\n[rt]   host pc 0x1\n", "signal 11 at host address 0x0"),
                (1, "can't load the game code\n", "can't load the game code (1)")):
            log.write_text(text)
            self.assertEqual(reason, tools.failure(status), text)

    def test_mod_errors(self):
        self.program(tools.dcotemod(), 'echo "$@" > "$0.args"; echo "ERROR: no such pack"; exit 1\n')
        self.assertEqual(["no such pack"], tools.mods(self.tmp, ["enable", "a"], tools.Job()))
        self.assertEqual(f"mods enable a --game {self.tmp}\n", Path(str(tools.dcotemod()) + ".args").read_text())

    def test_unpack(self):
        make_game(self.tmp / "in/app")
        self.program(tools.innoextract(), 'while [ "$1" != --output-dir ]; do shift; done\nprintf "[==] 50.0%%\\r"\ncp -R ' + str(self.tmp / "in") + '/. "$2"\n')
        seen = []
        for expected in ("DCoTE", "DCoTE 2"):
            folder = tools.unpack(self.tmp / "setup.exe", self.tmp / "Games", tools.Job(seen.append))
            self.assertEqual(expected, folder.name)
            self.assertTrue(game.check(folder).ok)
        self.assertEqual([0.5, 0.5], seen)
        self.program(tools.innoextract(), "echo 'Not a supported Inno Setup installer!'; exit 2\n")
        with self.assertRaisesRegex(tools.LauncherError, "offline backup installer"):
            tools.unpack(self.tmp / "x.exe", self.tmp / "Games", tools.Job())
        self.assertEqual(["DCoTE", "DCoTE 2"], sorted(f.name for f in (self.tmp / "Games").iterdir()))

    @unittest.skipUnless(os.environ.get("DCOTE_INSTALLER"), "set DCOTE_INNOEXTRACT and DCOTE_INSTALLER")
    def test_real_installer(self):
        tools.helpers().mkdir(parents=True)
        shutil.copy(os.environ["DCOTE_INNOEXTRACT"], tools.innoextract())
        folder = tools.unpack(Path(os.environ["DCOTE_INSTALLER"]), self.tmp / "Games", tools.Job())
        self.assertTrue(game.check(folder).ok)

    @unittest.skipUnless(os.environ.get("DCOTE_DCOTEMOD"), "set DCOTE_DCOTEMOD to the program")
    def test_real_dcotemod(self):
        import zipfile
        tools.helpers().mkdir(parents=True)
        (tools.helpers() / "dcotemod").symlink_to(Path(os.environ["DCOTE_DCOTEMOD"]).parent)
        folder = make_game(self.tmp / "game")
        (folder / "Scripts").mkdir()
        (folder / "Scripts/01_house.bat").write_text("")        # dcotemod knows the game by it
        for name in ("one", "two"):
            with zipfile.ZipFile(self.tmp / f"{name}.zip", "w") as z:
                z.writestr("modpack.json", json.dumps({"format": 2, "id": name, "name": name.title(), "version": "1.0"}))
                z.writestr("files/Resources/Test.txt", name)
            self.assertEqual(name, tools.pack_id(self.tmp / f"{name}.zip"))
            self.assertEqual([], tools.mods(folder, ["import", str(self.tmp / f"{name}.zip")], tools.Job()))
            self.assertEqual([], tools.mods(folder, ["enable", name], tools.Job()))
        self.assertEqual([("one", True), ("two", True)], [(p.id, p.enabled) for p in modpacks.list_packs(folder)])
        self.assertEqual([], tools.mods(folder, ["move", "two", "up"], tools.Job()))
        self.assertEqual(["two", "one"], [p.id for p in modpacks.list_packs(folder)])
        self.assertTrue(tools.need_applying(folder))
        self.assertEqual([], tools.mods(folder, ["apply"], tools.Job()))
        self.assertEqual("one", (folder / "mods/Resources/Test.txt").read_text())     # the lower pack wins
        for name in ("one", "two"):
            self.assertEqual([], tools.mods(folder, ["disable", name], tools.Job()))
        self.assertEqual([], tools.mods(folder, ["apply"], tools.Job()))
        self.assertFalse((folder / "mods/Resources/Test.txt").exists())


@unittest.skipUnless(sys.platform == "linux", "the launcher for Linux")
class RunningTests(unittest.TestCase):
    def test_knows_that_the_game_runs(self):
        """By the lock alone, as from another start of the Flatpak"""
        with tempfile.TemporaryDirectory() as tmp, mock.patch.dict(os.environ, XDG_DATA_HOME=tmp, DCOTE_HELPERS=tmp):
            program = Path(tmp) / "DCoTE_Recomp/bin/DCoTERecomp"
            program.parent.mkdir(parents=True)
            program.write_text("#!/bin/sh\nexec sleep 30\n")
            program.chmod(0o755)
            self.assertFalse(tools.running())
            process = tools.start(Path(tmp))
            try:
                self.assertTrue(tools.running())
            finally:
                process.kill()
                process.wait()
            self.assertFalse(tools.running())


class TextAndConfigTests(unittest.TestCase):
    def test_versions(self):
        self.assertTrue(tools.is_newer("0.10.0", "0.9.1"))
        self.assertFalse(tools.is_newer("0.5.1", "0.5.1"))

    def test_newest_release(self):
        import io
        repo = data.product()["repo"]

        def ask(page, *files, flatpak=""):
            answer = io.BytesIO(json.dumps({"tag_name": "v9.0.0", "html_url": page, "assets": [{"name": f} for f in files]}).encode())
            with mock.patch("urllib.request.urlopen", return_value=answer), mock.patch.dict(os.environ, {"FLATPAK_ID": flatpak}):
                return tools.newest_release()
        page = repo + "/releases/tag/v9.0.0"
        self.assertEqual(("9.0.0", page, None), ask(page, "DCoTE_Launcher_9.0.0_Linux.tar.xz"))
        self.assertIsNone(ask(page, "DCoTE_Launcher_9.0.0_Linux.tar.xz", flatpak="x"))
        self.assertEqual(("9.0.0", page, None), ask(page, "DCoTE_Launcher_9.0.0_SteamOS_Bazzite.flatpak", flatpak="x"))
        with self.assertRaises(ValueError):
            ask("https://github.com/someone/else", "DCoTE_Launcher_9.0.0_Linux.tar.xz")

    def test_release_download(self):
        repo = data.product()["repo"]
        name = "DCoTE_Launcher_9.0.0_Linux.tar.xz"
        good = {"name": name, "size": 1234, "browser_download_url": repo + "/releases/download/v9.0.0/" + name, "digest": "sha256:" + "ab" * 32}

        def asset(tag="v9.0.0", pre=False, **changes):
            return selfupdate.setup_asset({"tag_name": tag, "prerelease": pre, "assets": [{"name": "x.dmg"}, dict(good, **changes)]}, repo)
        self.assertEqual(selfupdate.Asset(name, good["browser_download_url"], "ab" * 32, 1234), asset())
        self.assertIsNone(asset(digest=None))                                     # without a SHA-256: only the page
        self.assertIsNone(asset(digest="sha256:xyz"))
        self.assertIsNone(asset(browser_download_url="https://example.com/" + name))
        self.assertIsNone(asset(size=0))
        self.assertIsNone(asset(tag="v9.0.0-linux.18"))                           # a test build of one system
        self.assertIsNone(asset(pre=True))

    def test_languages(self):
        texts = data.load("strings.json")
        for code, _name in i18n.LANGUAGES:
            self.assertEqual(set(texts["en"]), set(texts[code]), code)
        i18n.choose("fr")
        self.assertEqual("Jouer", i18n.t("btn_play"))
        i18n.choose("en")
        self.assertEqual("Found on This Computer", i18n.t("mac_found"))     # the text for Linux
        self.assertEqual("Add Your Game", i18n.t("mac_welcome"))

    def test_no_dashes_in_new_texts(self):
        table = json.loads((REPO / "platforms/shared/strings.json").read_text(encoding="utf-8"))
        for key, text in table["en"].items():
            if key == "key_none":  # the sign for an action without a key
                continue
            self.assertNotRegex(text, "[–—]", key)

    def test_texts(self):
        self.assertEqual("Graphics", i18n.t("nav_gfx"))
        self.assertEqual("Found in Heroic", i18n.t("setup_found_in", "Heroic"))

    def test_config_round_trip(self):
        tmp = tempfile.mkdtemp()
        old = os.environ.get("XDG_CONFIG_HOME")
        os.environ["XDG_CONFIG_HOME"] = tmp
        try:
            config.save({"game": "/x"})
            self.assertEqual({"game": "/x"}, config.load())
        finally:
            if old is None:
                del os.environ["XDG_CONFIG_HOME"]
            else:
                os.environ["XDG_CONFIG_HOME"] = old
            shutil.rmtree(tmp, ignore_errors=True)


def gtk_installed() -> bool:
    import subprocess
    check = 'import gi; gi.require_version("Gtk", "4.0"); gi.require_version("Adw", "1"); from gi.repository import Adw; assert (Adw.MAJOR_VERSION, Adw.MINOR_VERSION) >= (1, 5)'
    return subprocess.run([sys.executable, "-c", check], capture_output=True).returncode == 0


class FakeJob:
    def __init__(self):
        self.parts, self.texts = [], []

    def check(self):
        pass

    def progress(self, part):
        self.parts.append(part)

    def detail(self, text):
        self.texts.append(text)


class SelfUpdateTests(unittest.TestCase):
    """The launcher's own update, for a launcher that install.sh put in a prefix."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.tmp, ignore_errors=True)
        self.prefix = self.tmp / "prefix"
        self.lib = self.prefix / "share" / "dcote-launcher"
        env = mock.patch.dict(os.environ, {"XDG_CONFIG_HOME": str(self.tmp / "config"), "FLATPAK_ID": ""})
        env.start()
        self.addCleanup(env.stop)

    def build(self, version: str, start: str) -> Path:
        """A download as build.sh makes it, without the helpers, whose dcote-launcher only runs `start`."""
        top = self.tmp / ("build-" + version) / selfupdate.TOP
        shutil.copytree(HERE.parent / "dcote_launcher", top / "dcote_launcher", ignore=shutil.ignore_patterns("__pycache__", "data"))
        shutil.copytree(HERE.parent / "data", top / "data")
        shutil.copy(REPO / "assets/icon.svg", top / "data/icon.svg")
        shutil.copy(HERE.parent / "install.sh", top / "install.sh")
        shutil.copytree(REPO / "platforms/shared", top / "dcote_launcher/data/shared")
        (top / "dcote_launcher/data/shared/ModPacks").mkdir(exist_ok=True)
        product = json.loads((top / "dcote_launcher/data/shared/product.json").read_text(encoding="utf-8"))
        product["version"] = version
        (top / "dcote_launcher/data/shared/product.json").write_text(json.dumps(product), encoding="utf-8")
        (top / "dcote-launcher").write_text("#!/bin/sh\n" + start + "\n", encoding="utf-8")
        (top / "dcote-launcher").chmod(0o755)
        return top

    def archive(self, top: Path) -> Path:
        file = top.parent / ("DCoTE_Launcher_%s_Linux.tar.xz" % top.parent.name[6:])
        with tarfile_open(file) as tar:
            tar.add(top, arcname=selfupdate.TOP)
        return file

    def install_old(self, log: Path):
        import subprocess
        old = self.build("1.0.0", 'echo old >> "%s"' % log)
        subprocess.run(["/bin/sh", str(old / "install.sh"), "--prefix", str(self.prefix)], check=True, capture_output=True)

    def test_place(self):
        self.assertEqual("not_installed", selfupdate.place(HERE.parent))           # a checkout, or where it was unpacked
        with mock.patch.dict(os.environ, {"FLATPAK_ID": "x"}):
            self.assertEqual("flatpak", selfupdate.place(self.lib))
        self.lib.mkdir(parents=True)
        (self.lib / "dcote-launcher").write_text("")
        self.assertEqual("not_installed", selfupdate.place(self.lib))              # no command in bin
        (self.prefix / "bin").mkdir()
        (self.prefix / "bin/dcote-launcher").symlink_to(self.lib / "dcote-launcher")
        self.assertEqual("ok", selfupdate.place(self.lib))
        if os.geteuid() != 0:                                                      # root may change any folder
            (self.prefix / "share").chmod(0o555)
            self.addCleanup((self.prefix / "share").chmod, 0o755)
            self.assertEqual("no_write", selfupdate.place(self.lib))

    def test_download_and_verify(self):
        import dataclasses
        file = self.tmp / "source.bin"
        file.write_bytes(b"abc" * 50000)
        folder = self.tmp / "folder"
        folder.mkdir()
        right = selfupdate.Asset("x.tar.xz", file.as_uri(), selfupdate.sha256(file), file.stat().st_size)
        job = FakeJob()
        got = selfupdate.download(right, folder, job)
        self.assertEqual(file.read_bytes(), got.read_bytes())
        self.assertAlmostEqual(1.0, job.parts[-1])
        with self.assertRaises(selfupdate.UpdateError):
            selfupdate.download(dataclasses.replace(right, sha256="ab" * 32), folder, job)
        self.assertFalse((folder / "x.tar.xz").exists())                           # a wrong file isn't kept
        with self.assertRaises(selfupdate.UpdateError):
            selfupdate.download(selfupdate.Asset("y", (self.tmp / "missing").as_uri(), "ab" * 32, 3), folder, job)

    def test_unpack_refuses_files_outside(self):
        import io
        import tarfile
        bad = self.tmp / "bad.tar.xz"
        with tarfile.open(bad, "w:xz") as tar:
            info = tarfile.TarInfo(selfupdate.TOP + "/../evil")
            info.size = 1
            tar.addfile(info, io.BytesIO(b"x"))
        folder = self.tmp / "f1"
        folder.mkdir()
        with self.assertRaises(selfupdate.UpdateError):
            selfupdate.unpack(bad, folder)
        link = self.tmp / "link.tar.xz"
        with tarfile.open(link, "w:xz") as tar:
            info = tarfile.TarInfo(selfupdate.TOP + "/lib")
            info.type, info.linkname = tarfile.SYMTYPE, "../../etc/passwd"
            tar.addfile(info)
        folder = self.tmp / "f2"
        folder.mkdir()
        with self.assertRaises(selfupdate.UpdateError):
            selfupdate.unpack(link, folder)
        self.assertFalse((self.tmp / "evil").exists())

    def test_confirm_started(self):
        self.lib.mkdir(parents=True)
        folder = self.lib.parent / (selfupdate.FOLDER_PREFIX + "1")
        folder.mkdir()
        with mock.patch.dict(os.environ, {selfupdate.STARTED_VARIABLE: str(folder / "started")}):
            self.assertTrue(selfupdate.confirm_started(self.lib))
            self.assertNotIn(selfupdate.STARTED_VARIABLE, os.environ)              # the game doesn't get it
        self.assertTrue((folder / "started").exists())
        with mock.patch.dict(os.environ, {selfupdate.STARTED_VARIABLE: str(self.tmp / "started")}):
            self.assertFalse(selfupdate.confirm_started(self.lib))                 # only in an update's folder
        self.assertFalse((self.tmp / "started").exists())
        self.assertFalse(selfupdate.confirm_started(self.lib))

    def wait_for(self, condition, seconds=30):
        import time
        end = time.time() + seconds
        while time.time() < end and not condition():
            time.sleep(0.1)
        return condition()

    @unittest.skipUnless(gtk_installed(), "install.sh needs GTK 4 and libadwaita")
    def test_update_in_place(self):
        import subprocess
        log = self.tmp / "log"
        self.install_old(log)
        self.assertEqual("ok", selfupdate.place(self.lib))
        new = self.build("2.0.0", ': > "$DCOTE_UPDATE_STARTED"; echo new >> "%s"' % log)
        archive = self.archive(new)
        folder = selfupdate.make_folder(self.lib)
        unpacked = selfupdate.unpack(archive, folder)
        selfupdate.check(unpacked, "2.0.0")
        with self.assertRaises(selfupdate.UpdateError):
            selfupdate.check(unpacked, "2.0.1")
        launcher = subprocess.Popen(["sleep", "1"])                                # the launcher that closes
        selfupdate.install(unpacked, self.lib, folder, "1.0.0", launcher.pid, wait=20)
        self.assertEqual("2.0.0", json.loads((self.lib / "dcote_launcher/data/shared/product.json").read_text())["version"])
        self.assertFalse(log.exists())                                             # not before the launcher closed
        launcher.wait()
        self.assertTrue(self.wait_for(lambda: not folder.exists()), "the old launcher is deleted once the new one started")
        self.assertEqual("new\n", log.read_text())
        self.assertIsNone(selfupdate.take_failed_update())
        self.assertEqual("ok", selfupdate.place(self.lib))

    @unittest.skipUnless(gtk_installed(), "install.sh needs GTK 4 and libadwaita")
    def test_update_that_does_not_start_is_undone(self):
        log = self.tmp / "log"
        self.install_old(log)
        new = self.build("2.0.0", 'echo broken >> "%s"' % log)
        folder = selfupdate.make_folder(self.lib)
        unpacked = selfupdate.unpack(self.archive(new), folder)
        selfupdate.install(unpacked, self.lib, folder, "1.0.0", 999999999, wait=2)
        self.assertTrue(self.wait_for(lambda: not folder.exists()), "the old launcher is put back")
        self.assertEqual("1.0.0", json.loads((self.lib / "dcote_launcher/data/shared/product.json").read_text())["version"])
        self.assertTrue(self.wait_for(lambda: log.exists() and "old" in log.read_text()))
        self.assertEqual("broken\nold\n", log.read_text())
        self.assertEqual("1.0.0", selfupdate.take_failed_update())
        self.assertIsNone(selfupdate.take_failed_update())                         # said once
        self.assertEqual("ok", selfupdate.place(self.lib))

    @unittest.skipUnless(gtk_installed(), "install.sh needs GTK 4 and libadwaita")
    def test_failed_install_keeps_the_old_launcher(self):
        log = self.tmp / "log"
        self.install_old(log)
        new = self.build("2.0.0", "true")
        (new / "install.sh").write_text("#!/bin/sh\necho 'no room left'\nexit 1\n")
        folder = selfupdate.make_folder(self.lib)
        unpacked = selfupdate.unpack(self.archive(new), folder)
        with self.assertRaisesRegex(selfupdate.UpdateError, "no room left"):
            selfupdate.install(unpacked, self.lib, folder, "1.0.0", 999999999)
        self.assertEqual("1.0.0", json.loads((self.lib / "dcote_launcher/data/shared/product.json").read_text())["version"])
        self.assertEqual("ok", selfupdate.place(self.lib))


def tarfile_open(file):
    import tarfile
    return tarfile.open(file, "w:xz")


if __name__ == "__main__":
    unittest.main()


class HostCheck(unittest.TestCase):
    """The check before Join, against a stand-in host that answers like mp_net.h, and with nobody there."""

    def test_protocol_matches_mp_net(self):
        import re
        mp_net = REPO / "src/multiplayer/mp_net.h"
        if not mp_net.is_file():
            self.skipTest("mp_net.h not present")
        match = re.search(r"^#define\s+MP_VERSION\s+(\d+)\b", mp_net.read_text(encoding="utf-8"), re.M)
        self.assertIsNotNone(match)
        self.assertEqual(tools.MULTIPLAYER_PROTOCOL, int(match.group(1)))

    def test_check_host(self):
        import socket
        import threading
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as host:
            host.bind(("", 0))   # as the game binds
            port = host.getsockname()[1]
            self.assertIsNotNone(tools.check_host_port(port), "a port in use can't host")

            def answer():
                d, frm = host.recvfrom(64)
                if len(d) == 16 and d[5] == 7:
                    host.sendto(b"DCMP" + bytes([tools.MULTIPLAYER_PROTOCOL, 8, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 2])
                                + b"01_HOUSE".ljust(24, b"\0") + bytes([3, 0, 1, 8]), frm)

            threading.Thread(target=answer, daemon=True).start()
            problem, info = tools.check_host("127.0.0.1", port, seconds=2)
            self.assertIsNone(problem)
            self.assertEqual(info.answer, "2/8 players in 01_HOUSE (Deathmatch, mods off), on Hard")
            self.assertEqual(info.level, "01_HOUSE")
            self.assertEqual(info.mode, "deathmatch")
            self.assertFalse(info.allow_mods)
            self.assertEqual(info.max_players, 8)

            def refuse_mods():
                d, frm = host.recvfrom(64)
                if len(d) == 16 and d[5] == 7:
                    host.sendto(b"DCMP" + bytes([tools.MULTIPLAYER_PROTOCOL, 3, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 5]), frm)

            threading.Thread(target=refuse_mods, daemon=True).start()
            problem, info = tools.check_host("127.0.0.1", port, seconds=2)
            self.assertIn("does not allow mods", problem)
            self.assertIsNone(info)
        problem, answer = tools.check_host("127.0.0.1", port, seconds=0.5)
        self.assertTrue(problem.startswith("No answer from a host at 127.0.0.1"))
        self.assertIsNone(answer)
        self.assertIsNotNone(tools.check_host("no-such-host.invalid", seconds=0.5)[0])


class SessionTests(unittest.TestCase):
    """The session file: mode, map, mod policy and difficulty (#202)."""

    def test_difficulty(self):
        host = tools.multiplayer_session("host", "Ann", difficulty=3, mode="deathmatch", level="02_STREETS_ONE",
                                         allow_mods=False, mods_active=False).splitlines()
        self.assertIn("difficulty=3", host)
        self.assertIn("mode=deathmatch", host)
        self.assertIn("level=02_STREETS_ONE", host)
        self.assertIn("allow_mods=0", host)
        self.assertIn("mods_active=0", host)
        self.assertIn("difficulty=2", tools.multiplayer_session("host", "Ann", difficulty=9).splitlines())
        self.assertIn("friendly_fire=0", host)
        self.assertIn("friendly_fire=1", tools.multiplayer_session("host", "Ann", friendly_fire=True).splitlines())
        self.assertIn("coop_enemies=0", host)
        self.assertIn("coop_enemies=1", tools.multiplayer_session("host", "Ann", coop_enemies=True).splitlines())
        guest = tools.multiplayer_session("join", "Bo", "10.0.0.2", 4, True, level="07_ESOTERIC_ORDER", mode="tdm", mods_active=True)
        self.assertNotIn("difficulty", guest)
        self.assertNotIn("allow_mods", guest)
        self.assertNotIn("friendly_fire", guest)
        self.assertNotIn("coop_enemies", guest)
        self.assertIn("address=10.0.0.2", guest.splitlines())
        self.assertIn("level=07_ESOTERIC_ORDER", guest.splitlines())
        self.assertIn("mode=tdm", guest.splitlines())
        self.assertIn("mods_active=1", guest.splitlines())

    def test_match_rules_and_lan_name(self):
        dm = tools.multiplayer_session("host", "Ann", mode="deathmatch", room_name="Friday Fight",
                                       weapon_set="shotguns", score_limit=20, time_limit=600, lives=5).splitlines()
        self.assertIn("server_name=Friday Fight", dm)
        self.assertIn("weapon_set=shotguns", dm)
        self.assertIn("score_limit=20", dm)
        self.assertIn("time_limit=600", dm)
        self.assertFalse(any(line.startswith("lives=") for line in dm))

        elim = tools.multiplayer_session("host", "Ann", mode="elimination",
                                         weapon_set="default", score_limit=20, time_limit=300, lives=3).splitlines()
        self.assertFalse(any(line.startswith("weapon_set=") for line in elim))
        self.assertFalse(any(line.startswith("score_limit=") for line in elim))
        self.assertIn("time_limit=300", elim)
        self.assertIn("lives=3", elim)

        coop = tools.multiplayer_session("host", "Ann", mode="coop", score_limit=10, time_limit=300, lives=2).splitlines()
        self.assertFalse(any(line.startswith(("score_limit=", "time_limit=", "lives=")) for line in coop))

        guest = tools.multiplayer_session("join", "Bo", "10.0.0.2", mode="deathmatch", room_name="Ignored",
                                          weapon_set="all", score_limit=50, time_limit=600, lives=3).splitlines()
        self.assertFalse(any(line.startswith(("server_name=", "weapon_set=", "score_limit=", "time_limit=", "lives="))
                             for line in guest))

    def test_suspend_and_restore_mods(self):
        tmp = Path(tempfile.mkdtemp())
        try:
            packs_dir = tmp / "mods" / "ModPacks"
            packs_dir.mkdir(parents=True)
            state = packs_dir / "modpacks.json"
            original = {"enabled": ["pack-a", "pack-b"], "order": ["pack-a", "pack-b"]}
            state.write_text(json.dumps(original), encoding="utf-8")
            self.assertTrue(modpacks.suspend_mods(tmp))
            suspended = json.loads(state.read_text(encoding="utf-8"))
            self.assertEqual(suspended["enabled"], [])
            self.assertEqual(suspended["order"], ["pack-a", "pack-b"])
            # Idempotent second suspend does not overwrite the original backup
            self.assertTrue(modpacks.suspend_mods(tmp))
            self.assertTrue(modpacks.restore_mods(tmp))
            restored = json.loads(state.read_text(encoding="utf-8"))
            self.assertEqual(restored, original)
            self.assertFalse(modpacks.restore_mods(tmp))
        finally:
            shutil.rmtree(tmp)


class PsyNetTests(unittest.TestCase):
    """Room codes, invites and the public list on the PsyNet server (#244), against a stand-in that answers LIST3 as
    psynet-server 2.0 does (docs/protocol.md)."""

    def test_join_targets(self):
        self.assertEqual(tools.parse_join_target("house-571"), ("room", "HOUSE-571", tools.PSYNET_SERVER))
        self.assertEqual(tools.parse_join_target("REEF-123-456@play.example.org:27779"),
                         ("room", "REEF-123-456", "play.example.org:27779"))
        self.assertEqual(tools.parse_join_target("192.168.1.20"), ("address", "192.168.1.20"))
        self.assertEqual(tools.parse_join_target("my-pc"), ("address", "my-pc"))
        self.assertEqual(tools.parse_join_target("HOUSE-571@bad host"), ("address", "HOUSE-571@bad host"))
        self.assertRegex(tools.generate_room_code(), r"^[A-Z]+-[0-9]{3}$")
        self.assertEqual(tools.parse_server("1.2.3.4"), ("1.2.3.4", 27779))
        self.assertIsNone(tools.parse_server("1.2.3.4:99999"))

    def test_session(self):
        host = tools.multiplayer_session("host", "Ann", room="HOUSE-571", server="1.2.3.4:27779", listed=True,
                                         room_name="Ann's | house").splitlines()
        for line in ("relay=1.2.3.4:27779", "room=HOUSE-571", "listed=1", "server_name=Ann's  house"):
            self.assertIn(line, host)
        guest = tools.multiplayer_session("join", "Bo", "", room="HOUSE-571", server="1.2.3.4:27779").splitlines()
        self.assertIn("room=HOUSE-571", guest)
        self.assertFalse(any(line.startswith(("address=", "listed=")) for line in guest))

    def test_public_list(self):
        import socket
        import threading
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as server:
            server.bind(("127.0.0.1", 0))
            port = server.getsockname()[1]

            def answer():
                d, frm = server.recvfrom(256)
                if d != b"PSYRELAY1|LIST3|dcote":
                    return
                server.sendto(b"PSYRELAY1|LIST_CHALLENGE|42-7", frm)
                d, frm = server.recvfrom(256)
                if d != b"PSYRELAY1|LIST3|dcote|42-7":
                    return
                server.sendto(f"PSYRELAY1|LOBBY|HOUSE-571|0.0.0.0|27777|1|8|coop|01_HOUSE|Ann|0|Ann's game|"
                              f"{tools.MULTIPLAYER_PROTOCOL}".encode(), frm)
                server.sendto(b"PSYRELAY1|LOBBY|REEF-100|0.0.0.0|27777|2|8|deathmatch|02_STREETS_ONE|Bo|0|Old|9", frm)
                server.sendto(b"PSYRELAY1|LIST_END|2", frm)

            threading.Thread(target=answer, daemon=True).start()
            rooms, problem = tools.query_public_rooms(f"127.0.0.1:{port}", seconds=2)
        self.assertIsNone(problem)
        self.assertEqual([r.code for r in rooms], ["HOUSE-571", "REEF-100"])
        self.assertTrue(rooms[0].joinable())
        self.assertEqual(rooms[0].summary(), "Ann: 1/8 in 01_HOUSE (Co-op)")
        self.assertFalse(rooms[1].joinable())
        self.assertIn("another version", rooms[1].summary())
        rooms, problem = tools.query_public_rooms(f"127.0.0.1:{port}", seconds=0.3)
        self.assertEqual(rooms, [])
        self.assertIn("No answer from the PsyNet server", problem)

    def test_public_list_lost_room_and_extra_fields(self):
        import socket
        import threading
        lobby = (f"PSYRELAY1|LOBBY|{{}}|0.0.0.0|27777|1|8|coop|01_HOUSE|Ann|0|Ann's game|"
                 f"{tools.MULTIPLAYER_PROTOCOL}|later-field")
        asks = []
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as server:
            server.bind(("127.0.0.1", 0))
            port = server.getsockname()[1]

            def answer():
                for attempt in range(2):
                    d, frm = server.recvfrom(256)
                    asks.append(d)
                    # the first answer loses REEF-100; LIST_END still counts it, so the launcher asks again
                    for code in (["HOUSE-571"] if attempt == 0 else ["HOUSE-571", "REEF-100"]):
                        server.sendto(lobby.format(code).encode(), frm)
                    server.sendto(b"PSYRELAY1|LIST_END|2", frm)

            threading.Thread(target=answer, daemon=True).start()
            rooms, problem = tools.query_public_rooms(f"127.0.0.1:{port}", seconds=2)
        self.assertIsNone(problem)
        self.assertEqual(len(asks), 2)
        self.assertEqual(sorted(r.code for r in rooms), ["HOUSE-571", "REEF-100"])
        self.assertEqual(rooms[0].name, "Ann's game")
        self.assertTrue(all(r.joinable() for r in rooms))

    def test_public_list_challenge_answer_fails(self):
        import errno
        import socket
        import threading
        from unittest import mock
        real = socket.socket

        class Unreachable(real):
            """The network goes away after the first request."""
            def sendto(self, data, to):
                if data.count(b"|") == 3:
                    raise OSError(errno.ENETUNREACH, "Network is unreachable")
                return super().sendto(data, to)

        with real(socket.AF_INET, socket.SOCK_DGRAM) as server:
            server.bind(("127.0.0.1", 0))
            port = server.getsockname()[1]

            def answer():
                d, frm = server.recvfrom(256)
                server.sendto(b"PSYRELAY1|LIST_CHALLENGE|abc", frm)

            threading.Thread(target=answer, daemon=True).start()
            with mock.patch("socket.socket", Unreachable):
                rooms, problem = tools.query_public_rooms(f"127.0.0.1:{port}", seconds=2)
        self.assertEqual(rooms, [])
        self.assertIn("Can't reach the PsyNet server", problem)

    def test_public_list_unsupported(self):
        import socket
        import threading
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as server:
            server.bind(("127.0.0.1", 0))
            port = server.getsockname()[1]

            def answer():
                d, frm = server.recvfrom(256)
                server.sendto(b"PSYRELAY1|UNSUPPORTED_GAME|dcote", frm)

            threading.Thread(target=answer, daemon=True).start()
            rooms, problem = tools.query_public_rooms(f"127.0.0.1:{port}", seconds=2)
        self.assertEqual(rooms, [])
        self.assertIn("doesn't take DCotE games", problem)

    def test_public_list_terminal_replies(self):
        import socket
        import threading
        cases = [
            (b"PSYRELAY1|UPDATE_REQUIRED|dcote", "too old"),
            (b"PSYRELAY1|ROOM_CLOSED|HOUSE-123", "closed"),
            (b"PSYRELAY1|INVALID_ROOM", "INVALID_ROOM"),
            (b"PSYRELAY1|BLOCKED_NAME", "BLOCKED_NAME"),
        ]
        for reply, expected in cases:
            with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as server:
                server.bind(("127.0.0.1", 0))
                port = server.getsockname()[1]

                def answer(payload=reply, sock=server):
                    d, frm = sock.recvfrom(256)
                    sock.sendto(payload, frm)

                threading.Thread(target=answer, daemon=True).start()
                rooms, problem = tools.query_public_rooms(f"127.0.0.1:{port}", seconds=2)
            self.assertEqual(rooms, [])
            self.assertIn(expected, problem)

    def test_coop_save_slots(self):
        import tempfile
        with tempfile.TemporaryDirectory() as td:
            folder = Path(td)
            (folder / "coop-slot1.save").write_text(
                "DCOTECOOPSAVE1\nslot=1\nsaved_at=1767225600\nlevel=04_JAIL_BREAK\n", encoding="utf-8"
            )
            (folder / "coop-slot3.save").write_text("CORRUPT\n", encoding="utf-8")
            labels = tools.coop_save_slot_labels(folder)
            self.assertEqual(labels[0], "New (unsaved)")
            self.assertEqual(labels[1], "Slot 1 (04_JAIL_BREAK, 2026-01-01)")
            self.assertEqual(labels[2], "Slot 2 (empty)")
            self.assertEqual(labels[3], "Slot 3 (unreadable)")

        coop_sess = tools.multiplayer_session("host", "Corey", mode="coop", coop_slot=2)
        self.assertIn("coop_slot=2\n", coop_sess)
        dm_sess = tools.multiplayer_session("host", "Corey", mode="deathmatch", coop_slot=2)
        self.assertNotIn("coop_slot=", dm_sess)
        join_sess = tools.multiplayer_session("join", "Alex", address="127.0.0.1", mode="coop", coop_slot=2)
        self.assertNotIn("coop_slot=", join_sess)


class LanDiscoveryTests(unittest.TestCase):
    """DCOTELAN1 beacons and live LAN discovery listener (#37)."""

    def test_parse_lan_beacon(self):
        v = tools.MULTIPLAYER_PROTOCOL
        ten = tools.parse_lan_beacon(f"DCOTELAN1|{v}|39741|2|8|deathmatch|02_STREETS_ONE|Ann|0|Friday Room", "192.168.1.10", now=10.0)
        self.assertIsNotNone(ten)
        self.assertTrue(ten.joinable())
        self.assertEqual(ten.action(), "Join")
        self.assertEqual(ten.name, "Friday Room")
        self.assertEqual(ten.address, "192.168.1.10")
        self.assertEqual(ten.port, 39741)

        nine = tools.parse_lan_beacon(f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Bo|0", "192.168.1.11", now=11.0)
        self.assertIsNotNone(nine)
        self.assertEqual(nine.name, "")
        self.assertTrue(nine.joinable())

        old_ver = tools.parse_lan_beacon(f"DCOTELAN1|{v - 1}|39741|1|8|coop|01_HOUSE|Bo|0|Old", "192.168.1.12", now=12.0)
        self.assertIsNotNone(old_ver)
        self.assertFalse(old_ver.joinable())
        self.assertEqual(old_ver.action(), "Other version")

        full = tools.parse_lan_beacon(f"DCOTELAN1|{v}|39741|8|8|coop|01_HOUSE|Bo|0|Full", "192.168.1.13", now=12.0)
        self.assertFalse(full.joinable())
        self.assertEqual(full.action(), "Full")

        pw = tools.parse_lan_beacon(f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Bo|1|Private", "192.168.1.14", now=12.0)
        self.assertFalse(pw.joinable())
        self.assertEqual(pw.action(), "Password")

        low_port = tools.parse_lan_beacon(f"DCOTELAN1|{v}|80|1|8|coop|01_HOUSE|Bo|0|Low", "192.168.1.15", now=12.0)
        self.assertIsNotNone(low_port)
        self.assertFalse(low_port.joinable())
        self.assertEqual(low_port.action(), "Invalid port")
        self.assertIn("invalid port", low_port.summary())

        alt_port = tools.parse_lan_beacon(f"DCOTELAN1|{v}|39745|1|8|coop|01_HOUSE|Bo|0|Alt", "192.168.1.16", now=12.0)
        self.assertIsNotNone(alt_port)
        self.assertTrue(alt_port.joinable())
        self.assertEqual(alt_port.endpoint(), "192.168.1.16:39745")
        self.assertEqual(ten.endpoint(), "192.168.1.10")

        self.assertEqual(tools.parse_host_address("192.168.1.10"), ("192.168.1.10", tools.MULTIPLAYER_PORT))
        self.assertEqual(tools.parse_host_address("my-host"), ("my-host", tools.MULTIPLAYER_PORT))
        self.assertEqual(tools.parse_host_address("192.168.1.10:39745"), ("192.168.1.10", 39745))
        for bad_addr in ("", "192.168.1.10:80", "192.168.1.10:70000", "192.168.1.10:abc", "::1", "host name"):
            self.assertIsNone(tools.parse_host_address(bad_addr), bad_addr)

        custom_port_session = tools.multiplayer_session("join", "Bo", "192.168.1.10", port=39745).splitlines()
        self.assertIn("address=192.168.1.10", custom_port_session)
        self.assertIn("port=39745", custom_port_session)

        for bad in (
            "",
            "OTHER|12|39741|1|8|coop|01_HOUSE|Ann|0",
            f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Ann",
            f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Ann|0|Name|Extra",
            f"DCOTELAN1|abc|39741|1|8|coop|01_HOUSE|Ann|0",
            f"DCOTELAN1|{v}|0|1|8|coop|01_HOUSE|Ann|0",
            f"DCOTELAN1|{v}|70000|1|8|coop|01_HOUSE|Ann|0",
            f"DCOTELAN1|{v}|39741|9|8|coop|01_HOUSE|Ann|0",
            f"DCOTELAN1|{v}|39741|1|0|coop|01_HOUSE|Ann|0",
            f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE||0",
            f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Ann|2",
            f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Ann|0|Bad\nName",
            f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Ann|0|" + ("x" * 49),
        ):
            self.assertIsNone(tools.parse_lan_beacon(bad, "192.168.1.20", now=10.0), bad)

    def test_lan_discovery_udp_order_and_expiry(self):
        import socket
        import time
        v = tools.MULTIPLAYER_PROTOCOL
        listener = tools.LanDiscovery()
        self.assertTrue(listener.start(0))
        try:
            port = listener._sock.getsockname()[1]
            with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sender:
                sender.sendto(f"DCOTELAN1|{v}|39741|1|8|coop|01_HOUSE|Ann|0|First".encode(), ("127.0.0.1", port))
            hosts = []
            for _ in range(20):
                hosts = listener.poll(timeout=5.0, now=100.0)
                if hosts:
                    break
                time.sleep(0.01)
            self.assertEqual([h.name for h in hosts], ["First"])
            # Seed an older host directly and confirm newest-first ordering and 5s expiry
            older = tools.parse_lan_beacon(f"DCOTELAN1|{v}|39743|2|8|tdm|02_STREETS_ONE|Bo|0|Older", "127.0.0.2", now=96.0)
            listener._hosts[f"{older.address}:{older.port}"] = older
            hosts = listener.poll(timeout=5.0, now=100.0)
            self.assertEqual([h.name for h in hosts], ["First", "Older"])
            hosts = listener.poll(timeout=5.0, now=102.0)
            self.assertEqual([h.name for h in hosts], ["First"])
            hosts = listener.poll(timeout=5.0, now=106.0)
            self.assertEqual(hosts, [])
        finally:
            listener.stop()


class CatchUpTests(unittest.TestCase):
    """Teleport to Player writes the request the game reads; the host can use it as well as a guest."""

    def setUp(self):
        self.dir = Path(tempfile.mkdtemp())
        make_game(self.dir)

    def tearDown(self):
        shutil.rmtree(self.dir)

    def status(self, text):
        (self.dir / "Engine" / "multiplayer-status.txt").write_text(text)

    def test_host_and_guest(self):
        for role in ("host", "join"):
            request = self.dir / "Engine" / "multiplayer-catchup.txt"
            request.unlink(missing_ok=True)
            self.status(f"state=playing\nrole={role}\nslot=0\nplayers=2\n")
            tools.request_catchup(self.dir)
            self.assertTrue(request.read_text().isdigit())

    def test_not_playing(self):
        with self.assertRaises(tools.LauncherError):
            tools.request_catchup(self.dir)
        self.status("state=waiting\nrole=join\nslot=-1\nplayers=0\n")
        with self.assertRaises(tools.LauncherError):
            tools.request_catchup(self.dir)

    def test_alone(self):
        self.status("state=playing\nrole=host\nslot=0\nplayers=1\n")
        with self.assertRaisesRegex(tools.LauncherError, "Nobody else"):
            tools.request_catchup(self.dir)
        self.assertFalse((self.dir / "Engine" / "multiplayer-catchup.txt").exists())
