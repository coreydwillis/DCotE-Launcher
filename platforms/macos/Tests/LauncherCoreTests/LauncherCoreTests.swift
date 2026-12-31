import Foundation
import XCTest
@testable import LauncherCore

/// The same checks as the Linux launcher's tests (platforms/linux/tests/test_core.py).
final class LauncherCoreTests: XCTestCase {
    static let signatures: [[UInt8]] = [
        "8B 4C 24 18 BF 01 00 00 00 C7",
        "6A 08 E8 ?? ?? ?? ?? 8B C8 E8 ?? ?? ?? ?? D8 0D ?? ?? ?? ?? D9 5C 24 08",
        "DB 44 24 50 7D 06 D8 05 ?? ?? ?? ?? D8 0D",
    ].map { $0.split(separator: " ").map { $0 == "??" ? 0x90 : UInt8($0, radix: 16)! } }

    /// A minimal PE header followed by the code signatures the fixes need.
    static func fakeExe(signatures: Bool = true, laa: Bool = false) -> [UInt8] {
        var head = [UInt8](repeating: 0, count: 0x200)
        head[0] = 0x4D; head[1] = 0x5A
        head[0x3C] = 0x80
        head[0x80] = 0x50; head[0x81] = 0x45
        head[0x80 + 0x16] = 0x02 | (laa ? 0x20 : 0)
        var body = [UInt8](repeating: 0xCC, count: 64)
        if signatures {
            for (i, s) in Self.signatures.enumerated() {
                if i > 0 { body.append(0xCC) }
                body += s
            }
        }
        body += [UInt8](repeating: 0xCC, count: 64)
        return head + body
    }

    var tmp: URL!

    override func setUpWithError() throws {
        Language.choose("en")
        tmp = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try FileManager.default.createDirectory(at: tmp, withIntermediateDirectories: true)
    }

    override func tearDownWithError() throws {
        try? FileManager.default.removeItem(at: tmp)
    }

    @discardableResult
    func makeGame(_ relative: String, signatures: Bool = true, laa: Bool = false, engine: String = "Engine") throws -> URL {
        let folder = tmp.appendingPathComponent(relative)
        let dir = folder.appendingPathComponent(engine)
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        try Data(Self.fakeExe(signatures: signatures, laa: laa)).write(to: dir.appendingPathComponent("CoCMainWin32.exe"))
        try Data("x".utf8).write(to: dir.appendingPathComponent("fmodex.dll"))
        return folder
    }

    func testCompatibleUntestedBuild() throws {
        let c = GameFinder.check(try makeGame("g"))
        XCTAssertTrue(c.ok, c.problems.joined(separator: " "))
        XCTAssertFalse(c.tested)
    }

    func testMissingSignatures() throws {
        let c = GameFinder.check(try makeGame("g", signatures: false))
        XCTAssertFalse(c.ok)
        XCTAssertEqual(2, c.problems.count)
    }

    func testMissingFolderAndExe() throws {
        XCTAssertFalse(GameFinder.check(tmp.appendingPathComponent("nothing")).ok)
        XCTAssertFalse(GameFinder.check(nil).ok)
        let empty = tmp.appendingPathComponent("empty")
        try FileManager.default.createDirectory(at: empty, withIntermediateDirectories: true)
        XCTAssertTrue(GameFinder.check(empty).problems.first?.contains("is missing") ?? false)
    }

    func testLargeAddressAwareDoesNotChangeTheHash() {
        let plain = Self.fakeExe(), laa = Self.fakeExe(laa: true)
        XCTAssertNotEqual(plain, laa)
        XCTAssertTrue(GameFinder.isLargeAddressAware(laa))
        XCTAssertFalse(GameFinder.isLargeAddressAware(plain))
        XCTAssertEqual(GameFinder.normalizedSHA1(plain), GameFinder.normalizedSHA1(laa))
    }

    func testNamesMatchWithoutCase() throws {
        XCTAssertTrue(GameFinder.check(try makeGame("g", engine: "ENGINE")).ok)
    }

    func testPatternSearch() {
        XCTAssertEqual(3, GameFinder.find([0x00, 0x01, 0x02, 0xAA, 0xBB, 0xCC], [0xAA, nil, 0xCC]))
        XCTAssertEqual(-1, GameFinder.find([0xAA, 0xBB], [0xAA, nil, 0xCC]))
    }

    func testFindsGamesInBottles() throws {
        try makeGame("Library/Application Support/CrossOver/Bottles/Games/drive_c/GOG Games/CoC")
        let found = GameFinder.search("macos", home: tmp)
        XCTAssertEqual(["crossover"], found.map { $0.runner })
        XCTAssertTrue(found[0].check.ok)
    }

    func testFindsAnExtractedGame() throws {
        try makeGame("Games/DCoTE/app")
        XCTAssertEqual(["folder"], GameFinder.search("macos", home: tmp).map { $0.runner })
    }

    func testNothingFound() {
        XCTAssertTrue(GameFinder.search("macos", home: tmp).isEmpty)
    }

    func testEngineFolderMeansTheGameFolder() throws {
        let game = try makeGame("g")
        XCTAssertEqual(game.path, GameFinder.gameFolder(game.appendingPathComponent("Engine")).path)
        XCTAssertEqual(game.path, GameFinder.gameFolder(game).path)
    }

    // ---- GOG's installer and other programs ----

    func testLastNumber() {
        XCTAssertEqual(45.6, Tool.lastNumber(in: "\r[=> ] 12.0% 3 MiB/s\r[==> ] 45.6% 3 MiB/s", after: "%"))
        XCTAssertEqual(0.25, Tool.lastNumber(in: "progress 0.125\nprogress 0.250\n", before: "progress "))
        XCTAssertNil(Tool.lastNumber(in: "ready", after: "%"))
    }

    func testUnpackErrors() {
        XCTAssertEqual("Could not write file: No space left on device",
                       Installer.reason("[==>  ] 12.0% 3 MiB/s\r\u{1B}[KCould not write file: No space left on device\n\r\u{1B}[KDone with 1 error.\n"))
        XCTAssertEqual(LauncherCore.t("mac_unpack_not_game"), Installer.reason("Not a supported Inno Setup installer!\nDone with 1 error.\n"))
    }

    func testToolOutputAndCancel() async throws {
        let sh = URL(fileURLWithPath: "/bin/sh")
        let result = try await Tool.run(sh, ["-c", "echo one; echo two >&2; exit 3"]) { _ in }
        XCTAssertEqual(3, result.status)
        XCTAssertEqual("one\ntwo\n", result.tail)
        let task = Task { try await Tool.run(sh, ["-c", "exec sleep 30"]) { _ in } }
        try await Task.sleep(for: .milliseconds(300))
        task.cancel()
        do {
            _ = try await task.value
            XCTFail("not cancelled")
        } catch is CancellationError {}
    }

    /// DCOTE_INNOEXTRACT: the program. DCOTE_INSTALLER: an installer made like GOG's, with the stand-in game.
    func testUnpacksAnInstaller() async throws {
        let env = ProcessInfo.processInfo.environment
        guard let tool = env["DCOTE_INNOEXTRACT"], let installer = env["DCOTE_INSTALLER"] else { throw XCTSkip("no installer to test") }
        let games = tmp.appendingPathComponent("Games")
        for name in ["DCoTE", "DCoTE 2"] {
            let game = try await Installer.unpack(URL(fileURLWithPath: installer), with: URL(fileURLWithPath: tool), into: games) { _ in }
            XCTAssertEqual(name, game.lastPathComponent)
            XCTAssertTrue(GameFinder.check(game).ok)
        }
        let other = tmp.appendingPathComponent("other.exe")
        try Data("MZ not an installer".utf8).write(to: other)
        do {
            _ = try await Installer.unpack(other, with: URL(fileURLWithPath: tool), into: games) { _ in }
            XCTFail("unpacked something else")
        } catch let error as LauncherError {
            XCTAssertEqual(LauncherCore.t("mac_unpack_not_game"), error.localizedDescription)
        }
        XCTAssertEqual(["DCoTE", "DCoTE 2"], try FileManager.default.contentsOfDirectory(atPath: games.path).sorted())
    }

    // ---- settings ----

    func testCzechDub() async throws {
        let game = try makeGame("g"), voices = game.appendingPathComponent("mods/.VoicePacks/Czech/Pc Sound/Voice")
        func make(_ name: String, _ files: [String: String]) throws -> URL {
            let folder = tmp.appendingPathComponent(name)
            for (file, text) in files {
                let url = folder.appendingPathComponent(file)
                try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
                try Data(text.utf8).write(to: url)
            }
            return folder
        }
        func zip(_ folder: URL) async throws -> URL {
            let file = tmp.appendingPathComponent(folder.lastPathComponent + ".zip")
            let result = try await Tool.run(URL(fileURLWithPath: "/usr/bin/ditto"), ["-c", "-k", folder.path, file.path]) { _ in }
            XCTAssertEqual(result.status, 0)
            return file
        }
        func exists(_ name: String) -> Bool { FileManager.default.fileExists(atPath: voices.appendingPathComponent(name).path) }

        let music = try await zip(make("music", ["Pc Sound/Music/a.ogg": "OggS"])), none = try await zip(make("none", ["a.txt": "x"]))
        for wrong in [music, none] {
            let added = try await CzechDub.add(wrong, to: game)
            XCTAssertFalse(added)
        }
        XCTAssertFalse(CzechDub.isAvailable(game))

        let good = ["Pc Sound/Voice/GLOBAL/000001.ogg": "OggS one", "Pc Sound/Voice/01_HOUSE/000002.ogg": "OggS two"]
        let first = try await CzechDub.add(zip(make("good", good.merging(["Pc Sound/Voice/GLOBAL/run.exe": "MZ"]) { a, _ in a })), to: game)
        XCTAssertTrue(first && CzechDub.isAvailable(game) && exists("GLOBAL/000001.ogg") && !exists("GLOBAL/run.exe"))

        let broken = try make("broken", good.merging(["Pc Sound/Voice/GLOBAL/000003.ogg": "not a sound"]) { a, _ in a })
        do {
            _ = try await CzechDub.add(broken, to: game)
            XCTFail("a file that is no sound was added")
        } catch is LauncherError {}
        XCTAssertTrue(exists("GLOBAL/000001.ogg"))

        let second = try await CzechDub.add(make("new", ["Voice/GLOBAL/000009.ogg": "OggS", "Voice/01_HOUSE/000002.ogg": "OggS"]), to: game)
        XCTAssertTrue(second && exists("GLOBAL/000009.ogg") && !exists("GLOBAL/000001.ogg"))
        XCTAssertEqual(try FileManager.default.contentsOfDirectory(atPath: game.appendingPathComponent("mods/.VoicePacks").path), ["Czech"])
    }

    func testSettingsAreReadAsTheGameReadsThem() {
        let s = GameSettings(text: "# comment\r\nbloom=2\r\nanti_aliasing=9\nhdr=x\n  modern_mouse=0\nsubtitle_color=-1\nunknown=1\n")
        XCTAssertEqual(2, s[.bloom])
        XCTAssertEqual(0, s[.antiAliasing], "out of range")
        XCTAssertEqual(0, s[.hdr], "not a number")
        XCTAssertEqual([0, -1, 60], [s[.modernMouse], s[.subtitleColor], s[.frameRate]])
    }

    func testOtherLinesStay() {
        let old = "# comment\nhdr_max_brightness=12\nbloom=2\nbloom=3\nhdr=1\n"
        XCTAssertEqual("# comment\nhdr_max_brightness=12\nbloom=1\nhdr=1\nskip_intro_videos=0\n",
                       GameSettings.text(old, changing: [.bloom: 1, .skipIntros: 0]))
    }

    func testSettingsFile() throws {
        let file = tmp.appendingPathComponent("data/Enhancements.cfg")
        XCTAssertEqual(GameSettings(), try GameSettings.load(file))
        try GameSettings.change([.bloom: 3], in: file)
        try "bloom=3\nhdr=1\n".write(to: file, atomically: true, encoding: .utf8)      // the game's menu
        let s = try GameSettings.change([.fieldOfView: 120], in: file)
        XCTAssertEqual([3, 1, 120], [s[.bloom], s[.hdr], s[.fieldOfView]])
        XCTAssertEqual(s, try GameSettings.load(file))
    }

    func testStepsOfAnEarlierVersion() {
        let old = "field_of_view=2\nsubtitle_size=1\nsanity_effects=4\nskip_intro=1\nraw_mouse_input=0\nbloom=1\n"
        let s = GameSettings(text: old)
        XCTAssertEqual([120, 125, 0, 31, 1], [s[.fieldOfView], s[.subtitleSize], s[.viewDistortion], s[.skipIntros], s[.modernMouse]])
        // they stay when something else changes
        let changed = GameSettings(text: GameSettings.text(old, changing: [.vsync: 0]))
        XCTAssertEqual([120, 125, 0, 31, 0], [changed[.fieldOfView], changed[.subtitleSize], changed[.viewDistortion], changed[.skipIntros], changed[.vsync]])
    }

    /// The Linux launcher reads the settings from this list.
    func testSharedListOfSettings() {
        let shared = Shared.json("settings.json").compactMapValues { $0 as? [Int] }
        let here = Dictionary(uniqueKeysWithValues: Setting.allCases.map { ($0.rawValue, [$0.range.lowerBound, $0.range.upperBound, $0.defaultValue]) })
        XCTAssertEqual(here, shared)
    }

    func testDefaultsAreInRange() {
        for setting in Setting.allCases { XCTAssertTrue(setting.range.contains(setting.defaultValue), setting.rawValue) }
    }

    func testKeyBindings() throws {
        let file = tmp.appendingPathComponent("Configuration.Data")
        try GameOptions.sample.write(to: file)
        var options = try XCTUnwrap(GameOptions.load(file))
        XCTAssertTrue(options.has(GameOptions.modern))
        XCTAssertEqual([false, true], [options.invertMouse, options.subtitles])
        let reload = try XCTUnwrap(GameAction.all.first { $0.id == "reload" }), jump = try XCTUnwrap(GameAction.all.first { $0.id == "jump" })
        let r = options[reload], space = options[jump]
        options.assign(try XCTUnwrap(space), to: reload)          // the other action gets the old key
        XCTAssertEqual([space, r], [options[reload], options[jump]])
        options = try XCTUnwrap(try GameOptions.change(in: file) { $0.apply(GameOptions.original); $0.invertMouse = true })
        XCTAssertEqual(options, GameOptions.load(file))
        XCTAssertTrue(options.has(GameOptions.original) && options.invertMouse)
        XCTAssertNil(GameOptions(Data("something else".utf8)))
    }

    func testUpdateVersions() {
        XCTAssertTrue(Updates.isNewer("0.10.0", than: "0.9.1"))
        XCTAssertFalse(Updates.isNewer("0.5.1", than: "0.5.1"))
        XCTAssertFalse(Updates.isNewer("0.5.1", than: "0.6.0"))
    }

    func testEveryLanguageHasTheSameTexts() {
        let texts = Shared.json("strings.json")
        func table(_ code: String) -> [String: String] { texts[code] as? [String: String] ?? [:] }
        let german = Set(table("de").keys)
        XCTAssertTrue(german.contains("mac_welcome") && german.contains("cheat_GodMode"))
        for language in Language.all {
            XCTAssertEqual([], german.subtracting(table(language.code).keys).sorted(), language.code)
        }
        Language.choose("fr")
        XCTAssertEqual("Jouer", t("btn_play"))
        Language.choose("en")
        XCTAssertEqual("Play", t("btn_play"))
    }

    func testRealGame() throws {
        guard let path = ProcessInfo.processInfo.environment["DCOTE_GAME"] else { throw XCTSkip("set DCOTE_GAME to a game folder") }
        let c = GameFinder.check(URL(fileURLWithPath: path))
        XCTAssertTrue(c.ok, c.problems.joined(separator: " "))
        XCTAssertTrue(c.tested, c.version)
    }

    func testBuiltInModPacks() throws {
        let game = tmp.appendingPathComponent("game"), folder = game.appendingPathComponent("mods/ModPacks")
        let snail = "dcote-launcher-snail-mail", fast = "dcote-launcher-fast-as-fuck"
        try FileManager.default.createDirectory(at: folder.appendingPathComponent(snail), withIntermediateDirectories: true)
        try Data(#"{"id": "\#(snail)", "name": "Edited"}"#.utf8).write(to: folder.appendingPathComponent("\(snail)/modpack.json"))
        ModPackReader.addBuiltIn(game)
        let packs = ModPackReader.list(game)
        XCTAssertEqual([snail, fast], packs.map(\.id))
        XCTAssertEqual([false, false], packs.map(\.enabled))
        XCTAssertEqual("Edited", packs.first?.name)                // the player's copy stays
        XCTAssertEqual(7, packs.last?.counts["settings"])
        try FileManager.default.removeItem(at: folder.appendingPathComponent(fast))
        ModPackReader.addBuiltIn(game)
        XCTAssertEqual([snail], ModPackReader.list(game).map(\.id))      // a deleted one doesn't come back
    }

    func testModPackOverlaps() throws {
        let packs = tmp.appendingPathComponent("game/mods/ModPacks")
        for (id, value) in [("one", "1"), ("two", "2"), ("off", "3")] {
            let files = packs.appendingPathComponent("\(id)/files/Pc Sound")
            try FileManager.default.createDirectory(at: files, withIntermediateDirectories: true)
            try Data().write(to: files.appendingPathComponent(id == "one" ? "Door.ogg" : "door.ogg"))
            let json = #"{"id": "\#(id)", "name": "Pack \#(id)", "settings": [{"xml": "Weapons.xml", "values": {"gun/ammo": "\#(value)"}}]}"#
            try Data(json.utf8).write(to: packs.appendingPathComponent("\(id)/modpack.json"))
        }
        try Data(#"{"order": ["two", "off", "one"], "enabled": ["one", "two"]}"#.utf8).write(to: packs.appendingPathComponent("modpacks.json"))
        let list = ModPackReader.list(tmp.appendingPathComponent("game"))
        XCTAssertEqual(["two", "off", "one"], list.map(\.id))
        XCTAssertEqual([["Pc Sound/door.ogg (from Pack one)"], [], ["Pc Sound/door.ogg (from Pack one)"]], list.map(\.fileOverlaps))
        XCTAssertEqual(["Settings/Weapons.xml / gun/ammo (from Pack one)"], list[0].settingOverlaps)
        XCTAssertTrue(list[1].settingOverlaps.isEmpty)
    }

    func testStrings() {
        XCTAssertEqual("Version 1.0", t("info_version", "1.0"))
        XCTAssertEqual("Dark Corners of the Earth Launcher", Product.value("name"))
        XCTAssertEqual("missing_key", t("missing_key"))
    }

    /// The check before Join, against a stand-in host that answers like mp_net.h, and with nobody there.
    func testHostCheck() throws {
        let port: UInt16 = 39761
        let fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        defer { close(fd) }
        var at = sockaddr_in()
        at.sin_family = sa_family_t(AF_INET)
        at.sin_port = port.bigEndian
        at.sin_addr.s_addr = INADDR_ANY   // as the game binds
        let bound = withUnsafePointer(to: &at) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { Darwin.bind(fd, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        XCTAssertEqual(bound, 0)
        XCTAssertNotNil(HostCheck.checkPort(port), "a port in use can't host")
        let host = Thread {
            var d = [UInt8](repeating: 0, count: 64)
            var from = sockaddr_in()
            var size = socklen_t(MemoryLayout<sockaddr_in>.size)
            let got = withUnsafeMutablePointer(to: &from) {
                $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { recvfrom(fd, &d, d.count, 0, $0, &size) }
            }
            guard got == 16, d[5] == 7 else { return }
            var pong: [UInt8] = Array("DCMP".utf8) + [HostCheck.protocolVersion, 8, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 2]
            pong += Array("01_HOUSE".utf8) + [UInt8](repeating: 0, count: 24 - 8) + [3, 0, 1, 8]
            _ = withUnsafePointer(to: &from) {
                $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { sendto(fd, pong, pong.count, 0, $0, size) }
            }
        }
        host.start()
        let result = HostCheck.check(address: "127.0.0.1", port: port, seconds: 2)
        XCTAssertNil(result.problem)
        XCTAssertEqual(result.info?.answer, "2/8 players in 01_HOUSE (Deathmatch, mods off), on Hard")
        XCTAssertEqual(result.info?.mode, "deathmatch")
        XCTAssertEqual(result.info?.allowMods, false)
        XCTAssertEqual(result.info?.maxPlayers, 8)
        let none = HostCheck.check(address: "127.0.0.1", port: port + 1, seconds: 0.5)
        XCTAssertTrue(none.problem?.hasPrefix("No answer from a host at 127.0.0.1") ?? false)
        XCTAssertNotNil(HostCheck.check(address: "no-such-host.invalid", seconds: 0.5).problem)
    }

    /// PsyNet (#244): room codes, invites and the public list, against a stand-in that answers LIST3 as psynet-server 2.0 does.
    func testPsyNet() throws {
        XCTAssertTrue(PsyNet.isRoomCode(PsyNet.newRoomCode()))
        XCTAssertTrue(PsyNet.isRoomCode("HOUSE-571-002"))
        XCTAssertFalse(PsyNet.isRoomCode("192.168.1.4"))
        XCTAssertEqual(PsyNet.parseRoom("house-571")?.room, "HOUSE-571")
        XCTAssertEqual(PsyNet.parseRoom("house-571")?.server, PsyNet.defaultServer)
        XCTAssertEqual(PsyNet.parseRoom("REEF-100@1.2.3.4:27779")?.server, "1.2.3.4:27779")
        XCTAssertNil(PsyNet.parseRoom("192.168.1.4"))
        XCTAssertEqual(PsyNet.parseServer("1.2.3.4")?.port, 27779)
        XCTAssertNil(PsyNet.parseServer("1.2.3.4:99999"))
        let room = PsyNet.parseLobby("PSYRELAY1|LOBBY|HOUSE-571|0.0.0.0|27777|1|8|coop|01_HOUSE|Ann|0|Ann's game|\(HostCheck.protocolVersion)|later")
        XCTAssertEqual(room?.name, "Ann's game")
        XCTAssertEqual(room?.joinable, true)
        XCTAssertEqual(room?.summary, "Ann's game, Ann: 1/8 in 01_HOUSE (Co-op)")

        let port: UInt16 = 39762
        let fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        defer { close(fd) }
        var at = sockaddr_in()
        at.sin_family = sa_family_t(AF_INET)
        at.sin_port = port.bigEndian
        at.sin_addr.s_addr = inet_addr("127.0.0.1")
        let bound = withUnsafePointer(to: &at) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { Darwin.bind(fd, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        XCTAssertEqual(bound, 0)
        let version = HostCheck.protocolVersion
        let server = Thread {
            // the first answer loses REEF-100; LIST_END still counts it, so the launcher asks again
            for attempt in 0..<2 {
                var d = [UInt8](repeating: 0, count: 256)
                var from = sockaddr_in()
                var size = socklen_t(MemoryLayout<sockaddr_in>.size)
                let got = withUnsafeMutablePointer(to: &from) {
                    $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { recvfrom(fd, &d, d.count, 0, $0, &size) }
                }
                guard got > 0 else { return }
                var answers = attempt == 0 ? ["HOUSE-571"] : ["HOUSE-571", "REEF-100"]
                answers = answers.map { "PSYRELAY1|LOBBY|\($0)|0.0.0.0|27777|1|8|coop|01_HOUSE|Ann|0|Ann's game|\(version)" }
                answers.append("PSYRELAY1|LIST_END|2")
                for text in answers {
                    let bytes = Array(text.utf8)
                    _ = withUnsafePointer(to: &from) {
                        $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { sendto(fd, bytes, bytes.count, 0, $0, size) }
                    }
                }
            }
        }
        server.start()
        let result = PsyNet.publicRooms(server: "127.0.0.1:\(port)", seconds: 2)
        XCTAssertNil(result.problem)
        XCTAssertEqual(result.rooms.map(\.code), ["HOUSE-571", "REEF-100"])
        let none = PsyNet.publicRooms(server: "127.0.0.1:\(port + 1)", seconds: 0.3)
        XCTAssertTrue(none.problem?.hasPrefix("No answer from the PsyNet server") ?? false)
    }

    func testModPackSuspendAndRestore() throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("dcote-mods-\(UUID().uuidString)")
        defer { try? FileManager.default.removeItem(at: dir) }
        let state = dir.appendingPathComponent("mods/ModPacks/modpacks.json")
        try FileManager.default.createDirectory(at: state.deletingLastPathComponent(), withIntermediateDirectories: true)
        let original = #"{"enabled":["pack-a"],"order":["pack-a"]}"#
        try original.write(to: state, atomically: true, encoding: .utf8)
        XCTAssertTrue(ModPackReader.suspend(dir))
        let suspendedData = try Data(contentsOf: state)
        let suspended = try XCTUnwrap(JSONSerialization.jsonObject(with: suspendedData) as? [String: Any])
        XCTAssertEqual(suspended["enabled"] as? [String], [])
        XCTAssertTrue(ModPackReader.restore(dir))
        let restoredText = try String(contentsOf: state, encoding: .utf8)
        XCTAssertEqual(restoredText, original)
        XCTAssertFalse(ModPackReader.restore(dir))
    }

    func testLanDiscovery() throws {
        let v = Int(HostCheck.protocolVersion)
        let ten = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|39741|2|8|deathmatch|02_STREETS_ONE|Ann|0|Friday Room",
                                                        senderIP: "192.168.1.10", now: 10))
        XCTAssertTrue(ten.joinable)
        XCTAssertEqual(ten.actionLabel, "Join")
        XCTAssertEqual(ten.name, "Friday Room")
        XCTAssertEqual(ten.address, "192.168.1.10")
        XCTAssertEqual(ten.port, 39741)

        let nine = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Bo|0",
                                                         senderIP: "192.168.1.11", now: 11))
        XCTAssertEqual(nine.name, "")
        XCTAssertTrue(nine.joinable)

        let oldVer = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v - 1)|39741|1|8|coop|01_HOUSE|Bo|0|Old",
                                                           senderIP: "192.168.1.12", now: 12))
        XCTAssertFalse(oldVer.joinable)
        XCTAssertEqual(oldVer.actionLabel, "Other version")

        let full = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|39741|8|8|coop|01_HOUSE|Bo|0|Full",
                                                         senderIP: "192.168.1.13", now: 12))
        XCTAssertFalse(full.joinable)
        XCTAssertEqual(full.actionLabel, "Full")

        let pw = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Bo|1|Private",
                                                       senderIP: "192.168.1.14", now: 12))
        XCTAssertFalse(pw.joinable)
        XCTAssertEqual(pw.actionLabel, "Password")

        let lowPort = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|80|1|8|coop|01_HOUSE|Bo|0|Low",
                                                            senderIP: "192.168.1.15", now: 12))
        XCTAssertFalse(lowPort.joinable)
        XCTAssertEqual(lowPort.actionLabel, "Invalid port")
        XCTAssertTrue(lowPort.summary.contains("invalid port"))

        let altPort = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|39745|1|8|coop|01_HOUSE|Bo|0|Alt",
                                                            senderIP: "192.168.1.16", now: 12))
        XCTAssertTrue(altPort.joinable)
        XCTAssertEqual(altPort.endpoint, "192.168.1.16:39745")
        XCTAssertEqual(ten.endpoint, "192.168.1.10")

        XCTAssertEqual(HostCheck.parseAddress("192.168.1.10")?.host, "192.168.1.10")
        XCTAssertEqual(HostCheck.parseAddress("192.168.1.10")?.port, HostCheck.defaultPort)
        XCTAssertEqual(HostCheck.parseAddress("192.168.1.10:39745")?.host, "192.168.1.10")
        XCTAssertEqual(HostCheck.parseAddress("192.168.1.10:39745")?.port, 39745)
        for badAddr in ["", "192.168.1.10:80", "192.168.1.10:70000", "192.168.1.10:abc", "::1", "host name"] {
            XCTAssertNil(HostCheck.parseAddress(badAddr), badAddr)
        }

        let badCases = [
            "",
            "OTHER|12|39741|1|8|coop|01_HOUSE|Ann|0",
            "DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Ann",
            "DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Ann|0|Name|Extra",
            "DCOTELAN1|abc|39741|1|8|coop|01_HOUSE|Ann|0",
            "DCOTELAN1|\(v)|0|1|8|coop|01_HOUSE|Ann|0",
            "DCOTELAN1|\(v)|70000|1|8|coop|01_HOUSE|Ann|0",
            "DCOTELAN1|\(v)|39741|9|8|coop|01_HOUSE|Ann|0",
            "DCOTELAN1|\(v)|39741|1|0|coop|01_HOUSE|Ann|0",
            "DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE||0",
            "DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Ann|2",
            "DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Ann|0|Bad\nName",
            "DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Ann|0|" + String(repeating: "x", count: 49),
        ]
        for bad in badCases {
            XCTAssertNil(LanListener.parseBeacon(bad, senderIP: "192.168.1.20", now: 10), bad)
        }

        let listener = LanListener()
        XCTAssertTrue(listener.start(port: 0))
        defer { listener.stop() }
        let port = listener.boundPort
        XCTAssertGreaterThan(port, 0)

        let sender = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        XCTAssertGreaterThanOrEqual(sender, 0)
        defer { close(sender) }
        var to = sockaddr_in()
        to.sin_family = sa_family_t(AF_INET)
        to.sin_port = port.bigEndian
        to.sin_addr.s_addr = inet_addr("127.0.0.1")
        let packet = Array("DCOTELAN1|\(v)|39741|1|8|coop|01_HOUSE|Ann|0|First".utf8)
        let sent = withUnsafePointer(to: &to) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { sendto(sender, packet, packet.count, 0, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        XCTAssertEqual(sent, packet.count)

        var initialHosts: [LanHost] = []
        for _ in 0..<20 {
            initialHosts = listener.poll(timeout: 5, now: 100)
            if !initialHosts.isEmpty { break }
            Thread.sleep(forTimeInterval: 0.01)
        }
        XCTAssertEqual(initialHosts.map(\.name), ["First"])
        let older = try XCTUnwrap(LanListener.parseBeacon("DCOTELAN1|\(v)|39743|2|8|tdm|02_STREETS_ONE|Bo|0|Older",
                                                          senderIP: "127.0.0.2", now: 96))
        listener.recordForTesting(older)
        XCTAssertEqual(listener.poll(timeout: 5, now: 100).map(\.name), ["First", "Older"])
        XCTAssertEqual(listener.poll(timeout: 5, now: 102).map(\.name), ["First"])
        XCTAssertTrue(listener.poll(timeout: 5, now: 106).isEmpty)
    }
}
