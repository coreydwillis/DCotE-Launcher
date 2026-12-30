import Foundation
import XCTest
@testable import LauncherCore

/// The launcher's own updates: what GitHub lists, and the whole install with a small stand-in app.
final class SelfUpdateTests: XCTestCase {
    var tmp: URL!

    override func setUpWithError() throws {
        Language.choose("en")
        tmp = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString).resolvingSymlinksInPath()
        try FileManager.default.createDirectory(at: tmp, withIntermediateDirectories: true)
    }

    override func tearDownWithError() throws {
        try? FileManager.default.removeItem(at: tmp)
    }

    static let digest = String(repeating: "ab", count: 32)

    func answer(tag: String = "v0.7.0", prerelease: Bool = false, url: String? = nil, digest: String? = "sha256:" + digest,
                name: String? = nil) -> Data {
        let name = name ?? "DCoTE_Launcher_\(tag.dropFirst())_macOS.dmg"
        var asset: [String: Any] = [
            "name": name, "size": 1234,
            "browser_download_url": url ?? "https://github.com/coreydwillis/DCotE-Launcher/releases/download/\(tag)/\(name)",
        ]
        asset["digest"] = digest
        let doc: [String: Any] = [
            "tag_name": tag, "prerelease": prerelease, "draft": false,
            "html_url": "https://github.com/coreydwillis/DCotE-Launcher/releases/tag/\(tag)",
            "assets": [["name": "DCoTE_Launcher_0.7.0_Windows_Setup.exe", "size": 5], asset],
        ]
        return try! JSONSerialization.data(withJSONObject: doc)
    }

    func testReleaseFromGitHub() throws {
        let release = try Updates.release(from: answer())
        XCTAssertEqual("0.7.0", release.version)
        XCTAssertEqual(Self.digest, release.file?.sha256)
        XCTAssertEqual(1234, release.file?.size)
        XCTAssertEqual("DCoTE_Launcher_0.7.0_macOS.dmg", release.file?.name)
        // without a digest, or from somewhere else: only the release page
        XCTAssertNil(try Updates.release(from: answer(digest: nil)).file)
        XCTAssertNil(try Updates.release(from: answer(digest: "sha256:xyz")).file)
        XCTAssertNil(try Updates.release(from: answer(url: "https://example.com/DCoTE_Launcher_0.7.0_macOS.dmg")).file)
        XCTAssertEqual("0.7.0", try Updates.release(from: answer(digest: nil)).version)
        // test builds of one system and pre-releases aren't offered, nor a release without the Mac file
        XCTAssertEqual("0", try Updates.release(from: answer(tag: "v0.6.9-macos.17")).version)
        XCTAssertEqual("0", try Updates.release(from: answer(prerelease: true)).version)
        XCTAssertEqual("0", try Updates.release(from: answer(name: "DCoTE_Launcher_0.7.0_Linux.tar.xz")).version)
        XCTAssertThrowsError(try Updates.release(from: Data("{}".utf8)))
    }

    func testSha256AndVerify() throws {
        let file = tmp.appendingPathComponent("abc")
        try Data("abc".utf8).write(to: file)
        XCTAssertEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", try SelfUpdate.sha256(of: file))
        let asset = Updates.Asset(name: "abc", url: URL(string: "https://example.com/abc")!,
                                  sha256: "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", size: 3)
        XCTAssertNoThrow(try SelfUpdate.verify(file, asset))
        let wrong = Updates.Asset(name: "abc", url: asset.url, sha256: Self.digest, size: 3)
        XCTAssertThrowsError(try SelfUpdate.verify(file, wrong))
        XCTAssertFalse(FileManager.default.fileExists(atPath: file.path))
    }

    func testPlace() throws {
        let app = tmp.appendingPathComponent("App.app")
        try FileManager.default.createDirectory(at: app, withIntermediateDirectories: true)
        XCTAssertEqual(.ok, SelfUpdate.place(of: app))
        XCTAssertEqual(.translocated, SelfUpdate.place(of: URL(fileURLWithPath: "/private/var/folders/x/AppTranslocation/1/d/App.app")))
        XCTAssertNotEqual(.ok, SelfUpdate.place(of: URL(fileURLWithPath: "/System/Applications/Chess.app")))
    }

    func testSwapAndFolders() throws {
        let fm = FileManager.default
        let a = tmp.appendingPathComponent("a"), b = tmp.appendingPathComponent("b")
        try fm.createDirectory(at: a, withIntermediateDirectories: false)
        try fm.createDirectory(at: b, withIntermediateDirectories: false)
        try Data("A".utf8).write(to: a.appendingPathComponent("f"))
        try Data("B".utf8).write(to: b.appendingPathComponent("f"))
        try SelfUpdate.swap(a, b)
        XCTAssertEqual("B", try String(contentsOf: a.appendingPathComponent("f"), encoding: .utf8))
        XCTAssertEqual("A", try String(contentsOf: b.appendingPathComponent("f"), encoding: .utf8))
        let first = try SelfUpdate.makeFolder(beside: a), second = try SelfUpdate.makeFolder(beside: a)
        XCTAssertFalse(fm.fileExists(atPath: first.path))
        XCTAssertTrue(fm.fileExists(atPath: second.path))
    }

    func testStartedAndFailedNotes() throws {
        let app = tmp.appendingPathComponent("App.app"), folder = try SelfUpdate.makeFolder(beside: app)
        let started = folder.appendingPathComponent("started")
        setenv(SelfUpdate.startedVariable, tmp.appendingPathComponent("elsewhere/started").path, 1)
        XCTAssertFalse(SelfUpdate.confirmStarted(app: app))
        setenv(SelfUpdate.startedVariable, started.path, 1)
        XCTAssertTrue(SelfUpdate.confirmStarted(app: app))
        XCTAssertTrue(FileManager.default.fileExists(atPath: started.path))
        XCTAssertNil(ProcessInfo.processInfo.environment[SelfUpdate.startedVariable])
        let note = tmp.appendingPathComponent("update-failed")
        XCTAssertNil(SelfUpdate.takeFailedUpdate(note))
        try Data("0.6.8".utf8).write(to: note)
        XCTAssertEqual("0.6.8", SelfUpdate.takeFailedUpdate(note))
        XCTAssertNil(SelfUpdate.takeFailedUpdate(note))
    }

    // ---- the whole update, with stand-in apps: a shell script that does what the launcher does when it starts ----

    /// An app whose program makes the file in DCOTE_UPDATE_STARTED when `starts`, and notes its version in `ran`.
    func makeApp(_ app: URL, id: String, version: String, starts: Bool) throws {
        let fm = FileManager.default
        try fm.createDirectory(at: app.appendingPathComponent("Contents/MacOS"), withIntermediateDirectories: true)
        let plist: [String: Any] = [
            "CFBundleIdentifier": id, "CFBundleShortVersionString": version, "CFBundleVersion": version,
            "CFBundleExecutable": "run", "CFBundlePackageType": "APPL", "CFBundleName": "Stand-in", "LSUIElement": true,
        ]
        try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
            .write(to: app.appendingPathComponent("Contents/Info.plist"))
        let program = app.appendingPathComponent("Contents/MacOS/run")
        let ran = tmp.appendingPathComponent("ran").path
        try ("#!/bin/sh\nprintf '%s\\n' '\(version)' >> '\(ran)'\n" + (starts ? "[ -n \"$DCOTE_UPDATE_STARTED\" ] && touch \"$DCOTE_UPDATE_STARTED\"\n" : ""))
            .write(to: program, atomically: true, encoding: .utf8)
        try fm.setAttributes([.posixPermissions: 0o755], ofItemAtPath: program.path)
        XCTAssertEqual(0, SelfUpdate.run("/usr/bin/codesign", ["--force", "--sign", "-", app.path]))
    }

    /// The new version in a disk image, as a release has it.
    func makeImage(id: String, version: String, starts: Bool) throws -> URL {
        let source = tmp.appendingPathComponent("image")
        try makeApp(source.appendingPathComponent("Stand-in.app"), id: id, version: version, starts: starts)
        let image = tmp.appendingPathComponent("new.dmg")
        XCTAssertEqual(0, SelfUpdate.run("/usr/bin/hdiutil", ["create", "-volname", "Stand-in", "-srcfolder", source.path, "-format", "UDZO", image.path]))
        return image
    }

    /// From the disk image to the new version that runs, with the old one gone.
    func update(starts: Bool) throws -> (app: URL, folder: URL, note: URL) {
        try XCTSkipIf(ProcessInfo.processInfo.environment["DCOTE_SKIP_SELF_UPDATE"] != nil)
        let id = "io.github.coreydwillis.dcote-update-test-\(UUID().uuidString.prefix(8))"
        let app = tmp.appendingPathComponent("Apps/Stand-in.app")
        try makeApp(app, id: id, version: "1.0", starts: true)
        let image = try makeImage(id: id, version: "2.0", starts: starts)
        XCTAssertEqual(.ok, SelfUpdate.place(of: app))
        let folder = try SelfUpdate.makeFolder(beside: app)
        let new = try SelfUpdate.unpack(image, app: "Stand-in.app", into: folder)
        XCTAssertThrowsError(try SelfUpdate.check(new, bundleID: id, version: "3.0"))
        XCTAssertThrowsError(try SelfUpdate.check(new, bundleID: "other", version: "2.0"))
        XCTAssertNoThrow(try SelfUpdate.check(new, bundleID: id, version: "2.0"))
        // the launcher that quits: a process that ends soon
        let launcher = Process()
        launcher.executableURL = URL(fileURLWithPath: "/bin/sleep")
        launcher.arguments = ["1"]
        try launcher.run()
        let note = tmp.appendingPathComponent("support/update-failed")
        try SelfUpdate.install(new, over: app, folder: folder, failedNote: note, version: "1.0", pid: launcher.processIdentifier, wait: 5)
        return (app, folder, note)
    }

    func version(_ app: URL) -> String? {
        NSDictionary(contentsOf: app.appendingPathComponent("Contents/Info.plist"))?["CFBundleShortVersionString"] as? String
    }

    func waitFor(_ seconds: Double, _ done: () -> Bool) -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end {
            if done() { return true }
            Thread.sleep(forTimeInterval: 0.2)
        }
        return done()
    }

    func testUpdateInPlace() throws {
        let (app, folder, note) = try update(starts: true)
        let fm = FileManager.default
        XCTAssertTrue(waitFor(60) { !fm.fileExists(atPath: folder.path) }, "the old version is still there")
        XCTAssertEqual("2.0", version(app))
        XCTAssertTrue((try? String(contentsOf: tmp.appendingPathComponent("ran"), encoding: .utf8))?.contains("2.0") == true)
        XCTAssertFalse(fm.fileExists(atPath: note.path))
    }

    func testUpdateThatDoesNotStartIsUndone() throws {
        let (app, folder, note) = try update(starts: false)
        let fm = FileManager.default
        XCTAssertTrue(waitFor(60) { !fm.fileExists(atPath: folder.path) }, "the script didn't finish")
        XCTAssertEqual("1.0", version(app))
        XCTAssertEqual("1.0", SelfUpdate.takeFailedUpdate(note))
    }
}
