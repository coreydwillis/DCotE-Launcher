import AppKit
import LauncherCore

/// DCoTE Recomp, the macOS version of the game's program, in the launcher's Contents/Helpers.
enum Recomp {
    static let helpers = Bundle.main.bundleURL.appending(path: "Contents/Helpers")
    static let innoextract = helpers.appending(path: "innoextract")
    static let bundle = helpers.appending(path: "DCoTE Recomp.app")
    static let program = bundle.appending(path: "Contents/MacOS/DCoTERecomp")

    static var included: Bool { FileManager.default.isExecutableFile(atPath: program.path) }
    static let multiplayerScript = Shared.directory.appending(path: "multiplayer/launch-native.sh")
    static var multiplayerAvailable: Bool { FileManager.default.fileExists(atPath: multiplayerScript.path) }

    static func validCode(_ code: String) -> Bool {
        code.utf8.count == 8 && UInt32(code, radix: 16).map { $0 != 0 } == true &&
            code.utf8.allSatisfy { (48...57).contains($0) || (65...70).contains($0) || (97...102).contains($0) }
    }

    static func validAddress(_ address: String) -> Bool {
        let parts = address.split(separator: ".", omittingEmptySubsequences: false)
        return address != "0.0.0.0" && parts.count == 4 && parts.allSatisfy {
            !$0.isEmpty && $0.utf8.allSatisfy { (48...57).contains($0) } && UInt8($0) != nil
        }
    }

    @MainActor
    static func startMultiplayer(_ game: URL, role: String, address: String, code: String, data: URL,
                                 ended: @escaping @MainActor @Sendable (Int32) -> Void) throws {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/bin/sh")
        process.arguments = [multiplayerScript.path, role, address, code, game.path, ModTool.program.path, program.path, data.path]
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        process.terminationHandler = { process in
            let status = process.terminationStatus
            Task { @MainActor in ended(status) }
        }
        if let id = Bundle(url: bundle)?.bundleIdentifier {
            NSApp.yieldActivation(toApplicationWithBundleIdentifier: id)
        }
        try process.run()
    }

    static var version: String {
        Bundle(url: bundle)?.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
    }

    /// Brings a game that is running to the front.
    @MainActor
    static func showRunning() -> Bool {
        guard let id = Bundle(url: bundle)?.bundleIdentifier,
              let game = NSRunningApplication.runningApplications(withBundleIdentifier: id).first(where: { !$0.isTerminated }) else { return false }
        NSApp.yieldActivation(to: game)
        return game.activate()
    }

    /// Makes the game code for this Mac from the player's copy. It's quick when that's already done.
    static func prepare(_ game: URL, progress: @escaping @Sendable (Double) -> Void) async throws {
        let result = try await Tool.run(program, ["--prepare", game.path]) { text in
            if let part = Tool.lastNumber(in: text, before: "progress ") { progress(min(part, 1)) }
        }
        guard result.status == 0 else {
            let reason = result.tail.split(whereSeparator: \.isNewline).last { $0.hasPrefix("error ") }
            throw LauncherError(reason.map { String($0.dropFirst(6)) } ?? t("mac_prepare_failed", result.status))
        }
    }

    /// Starts the game. It shows its own errors, and keeps its log because the error stream goes to /dev/null.
    @MainActor
    static func start(_ game: URL, ended: @escaping @MainActor @Sendable () -> Void) throws {
        let process = Process()
        process.executableURL = program
        process.arguments = ["CoCMainWin32.exe", game.path]
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        process.terminationHandler = { _ in
            Task { @MainActor in ended() }
        }
        if let id = Bundle(url: bundle)?.bundleIdentifier {
            NSApp.yieldActivation(toApplicationWithBundleIdentifier: id)
        }
        try process.run()
    }
}
