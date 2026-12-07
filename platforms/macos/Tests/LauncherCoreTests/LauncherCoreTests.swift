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

    func testNothingFound() {
        XCTAssertTrue(GameFinder.search("macos", home: tmp).isEmpty)
    }

    func testRealGame() throws {
        guard let path = ProcessInfo.processInfo.environment["DCOTE_GAME"] else { throw XCTSkip("set DCOTE_GAME to a game folder") }
        let c = GameFinder.check(URL(fileURLWithPath: path))
        XCTAssertTrue(c.ok, c.problems.joined(separator: " "))
        XCTAssertTrue(c.tested, c.version)
    }

    func testBuiltInModPacks() throws {
        // the repository's payload/ModPacks, laid out as in a game folder
        let repo = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
        let game = tmp.appendingPathComponent("game")
        try FileManager.default.createDirectory(at: game.appendingPathComponent("mods"), withIntermediateDirectories: true)
        try FileManager.default.copyItem(at: repo.appendingPathComponent("payload/ModPacks"),
                                         to: game.appendingPathComponent("mods/ModPacks"))
        let packs = ModPackReader.list(game)
        XCTAssertEqual(5, packs.count)
        XCTAssertTrue(packs.allSatisfy { $0.broken.isEmpty && !$0.summary().isEmpty })
    }

    func testStrings() {
        XCTAssertEqual("Version 1.0", t("info_version", "1.0"))
        XCTAssertEqual("Dark Corners of the Earth Launcher", Product.value("name"))
        XCTAssertEqual("missing_key", t("missing_key"))
    }
}
