import CryptoKit
import Darwin
import Foundation

/// Installs a newer release over the app that runs, in the same place. The launcher downloads the disk image itself, and
/// a file that an app downloads with URLSession has no quarantine flag, so macOS doesn't treat the new version as a fresh
/// download: no Gatekeeper prompt, and the Dock and the player's shortcuts keep working. The steps:
///   1. makeFolder: a hidden folder beside the app, on the same disk, so that the swap is one rename
///   2. download: the release's .dmg into it, then verify: its size and SHA-256 against what GitHub lists for it
///   3. unpack: copy the app out of the disk image; check: its name, version and signature, and no quarantine flag
///   4. install: swap the two apps in one step (renamex_np RENAME_SWAP), so the old one waits in the folder, then start a
///      small script that opens the new one once this process ended. The new one makes the file in DCOTE_UPDATE_STARTED
///      (confirmStarted), and the script deletes the folder with the old one. If that file isn't there after two
///      minutes, the script puts the old version back, opens it, and leaves a note for takeFailedUpdate.
/// DCoTE Recomp is inside the app (Contents/Helpers), so it's replaced with it.
public enum SelfUpdate {
    public enum Place: Equatable, Sendable {
        case ok
        /// started from the disk image, or from another place that can't change
        case readOnly
        /// macOS runs a downloaded app that wasn't moved from a hidden copy (App Translocation)
        case translocated
        /// a folder the player can't change
        case notWritable
    }

    public static let folderPrefix = ".dcote-launcher-update-"
    /// The new app makes this file once it started: set for it by the script.
    public static let startedVariable = "DCOTE_UPDATE_STARTED"
    /// How long the script waits for the new version to start before it puts the old one back.
    public static let startSeconds = 120

    // ---- 1 ----

    public static func place(of app: URL) -> Place {
        let path = app.standardizedFileURL.path
        if path.contains("/AppTranslocation/") { return .translocated }
        var info = statfs()
        if statfs(path, &info) == 0, info.f_flags & UInt32(MNT_RDONLY) != 0 { return .readOnly }
        // moving a folder to another folder changes both it and the folder it's in
        let parent = app.deletingLastPathComponent().path
        return access(parent, W_OK) == 0 && access(path, W_OK) == 0 ? .ok : .notWritable
    }

    /// A new folder beside the app. Folders that earlier updates left go first.
    public static func makeFolder(beside app: URL) throws -> URL {
        let fm = FileManager.default
        let parent = app.deletingLastPathComponent()
        for name in (try? fm.contentsOfDirectory(atPath: parent.path)) ?? [] where name.hasPrefix(folderPrefix) {
            try? fm.removeItem(at: parent.appendingPathComponent(name))
        }
        let folder = parent.appendingPathComponent(folderPrefix + UUID().uuidString)
        try fm.createDirectory(at: folder, withIntermediateDirectories: false)
        return folder
    }

    // ---- 2 ----

    /// Cancelling the task stops the download and throws CancellationError.
    public static func download(_ asset: Updates.Asset, into folder: URL, progress: @escaping @Sendable (Double) -> Void) async throws -> URL {
        let file = folder.appendingPathComponent(asset.name)
        var request = URLRequest(url: asset.url, timeoutInterval: 60)
        request.setValue("DCoTE-Launcher", forHTTPHeaderField: "User-Agent")
        let download = Download()
        defer { download.finish() }
        try await withTaskCancellationHandler {
            try await withCheckedThrowingContinuation { (done: CheckedContinuation<Void, any Error>) in
                let task = URLSession.shared.downloadTask(with: request) { temporary, response, error in
                    if let error {
                        done.resume(throwing: (error as? URLError)?.code == .cancelled ? CancellationError() : error)
                    } else if let temporary, (response as? HTTPURLResponse)?.statusCode == 200 {
                        // the temporary file is deleted when this returns
                        do {
                            try FileManager.default.moveItem(at: temporary, to: file)
                            done.resume()
                        } catch {
                            done.resume(throwing: error)
                        }
                    } else {
                        done.resume(throwing: URLError(.badServerResponse))
                    }
                }
                download.start(task, progress: progress)
            }
        } onCancel: {
            download.cancel()
        }
        return file
    }

    /// The file is the one GitHub lists for the release, or it's deleted.
    public static func verify(_ file: URL, _ asset: Updates.Asset) throws {
        let size = (try? file.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? -1
        guard size == asset.size, try sha256(of: file) == asset.sha256 else {
            try? FileManager.default.removeItem(at: file)
            throw LauncherError(t("mac_upd_bad_file"))
        }
    }

    public static func sha256(of file: URL) throws -> String {
        let handle = try FileHandle(forReadingFrom: file)
        defer { try? handle.close() }
        var hash = SHA256()
        while let chunk = try handle.read(upToCount: 1 << 20), !chunk.isEmpty {
            hash.update(data: chunk)
        }
        return hash.finalize().map { String(format: "%02x", $0) }.joined()
    }

    // ---- 3 ----

    /// Copies the app named `name` (Dark Corners of the Earth Launcher.app) out of the disk image, into the folder.
    public static func unpack(_ image: URL, app name: String, into folder: URL) throws -> URL {
        let mount = folder.appendingPathComponent("mount"), copy = folder.appendingPathComponent("new.app")
        try FileManager.default.createDirectory(at: mount, withIntermediateDirectories: false)
        var attached = false
        // The .dmg SHA-256 was already verified by verify() and the app signature is checked by check();
        // -noverify avoids intermittent diskimagesiod verification failures on macOS.
        for attempt in 1...3 {
            if run("/usr/bin/hdiutil", ["attach", "-nobrowse", "-readonly", "-noautoopen", "-noverify", "-mountpoint", mount.path, image.path]) == 0 {
                attached = true
                break
            }
            if attempt < 3 {
                Thread.sleep(forTimeInterval: 1.0)
            }
        }
        guard attached else {
            throw LauncherError(t("mac_upd_bad_file"))
        }
        let copied = run("/usr/bin/ditto", [mount.appendingPathComponent(name).path, copy.path])
        if run("/usr/bin/hdiutil", ["detach", mount.path]) != 0 {
            _ = run("/usr/bin/hdiutil", ["detach", mount.path, "-force"])
        }
        try? FileManager.default.removeItem(at: mount)
        guard copied == 0 else { throw LauncherError(t("mac_upd_bad_file")) }
        return copy
    }

    /// The new app is this app in the version of the release, its signature holds, and nothing in it is quarantined.
    public static func check(_ app: URL, bundleID: String, version: String) throws {
        let info = NSDictionary(contentsOf: app.appendingPathComponent("Contents/Info.plist"))
        guard info?["CFBundleIdentifier"] as? String == bundleID, info?["CFBundleShortVersionString"] as? String == version,
              run("/usr/bin/codesign", ["--verify", "--deep", "--strict", app.path]) == 0 else {
            throw LauncherError(t("mac_upd_bad_file"))
        }
        clearQuarantine(app)
    }

    /// Takes the quarantine flag off the app and everything in it, in case the disk image had one.
    public static func clearQuarantine(_ app: URL) {
        let name = "com.apple.quarantine"
        removexattr(app.path, name, XATTR_NOFOLLOW)
        guard let items = FileManager.default.enumerator(at: app, includingPropertiesForKeys: nil) else { return }
        for case let item as URL in items {
            removexattr(item.path, name, XATTR_NOFOLLOW)
        }
    }

    // ---- 4 ----

    /// Swaps the new app into the place of the app, and starts the script that opens it once process `pid` ended. After
    /// it returns, the caller quits. When it throws, the app is as it was.
    ///   failedNote: the file the script writes `version` (the one that runs now) into when it puts it back
    ///   wait: seconds the script waits for the new version to start
    public static func install(_ new: URL, over app: URL, folder: URL, failedNote: URL, version: String, pid: Int32,
                               wait: Int = startSeconds) throws {
        try swap(new, app)
        // `new` is the old app now
        let script = Process()
        script.executableURL = URL(fileURLWithPath: "/bin/sh")
        script.arguments = ["-c", relaunch, "sh", String(pid), app.path, folder.path, new.path, failedNote.path, version, String(wait * 10)]
        script.standardInput = FileHandle.nullDevice
        script.standardOutput = FileHandle.nullDevice
        script.standardError = FileHandle.nullDevice
        do {
            try script.run()
        } catch {
            try? swap(new, app)
            throw error
        }
    }

    /// Exchanges two items in one step. On a disk without that (HFS+), with three renames.
    public static func swap(_ a: URL, _ b: URL) throws {
        if renamex_np(a.path, b.path, UInt32(RENAME_SWAP)) == 0 { return }
        let code = errno
        guard code == ENOTSUP || code == EINVAL else { throw POSIXError(POSIXErrorCode(rawValue: code) ?? .EIO) }
        let aside = a.deletingLastPathComponent().appendingPathComponent("swap-" + UUID().uuidString)
        guard Darwin.rename(b.path, aside.path) == 0 else { throw posixError() }
        guard Darwin.rename(a.path, b.path) == 0 else {
            let error = posixError()
            Darwin.rename(aside.path, b.path)
            throw error
        }
        guard Darwin.rename(aside.path, a.path) == 0 else { throw posixError() }
    }

    private static func posixError() -> POSIXError {
        POSIXError(POSIXErrorCode(rawValue: errno) ?? .EIO)
    }

    /// $1 the launcher's pid, $2 the app, $3 the folder, $4 the old app, $5 the note, $6 the old version, $7 tenths of a
    /// second to wait for the start. Every path is an argument, so no character in one can change the script.
    static let relaunch = #"""
        i=0
        while kill -0 "$1" 2>/dev/null && [ "$i" -lt 600 ]; do i=$((i + 1)); sleep 0.1; done
        started="$3/started"
        /usr/bin/open --env "DCOTE_UPDATE_STARTED=$started" "$2"
        i=0
        while [ ! -e "$started" ] && [ "$i" -lt "$7" ]; do i=$((i + 1)); sleep 0.1; done
        if [ -e "$started" ]; then rm -rf "$3"; exit 0; fi
        # the new version didn't start: the old one comes back
        if mv "$2" "$3/failed.app" && mv "$4" "$2"; then
            mkdir -p "$(dirname "$5")" && printf '%s' "$6" > "$5"
            /usr/bin/open "$2"
            rm -rf "$3"
        fi
        """#

    /// Called first when the app starts: after an update, tells the script that the new version started.
    @discardableResult
    public static func confirmStarted(app: URL) -> Bool {
        guard let value = ProcessInfo.processInfo.environment[startedVariable] else { return false }
        unsetenv(startedVariable)   // not for the game
        let file = URL(fileURLWithPath: value).standardizedFileURL, folder = file.deletingLastPathComponent()
        guard file.lastPathComponent == "started", folder.lastPathComponent.hasPrefix(folderPrefix),
              folder.deletingLastPathComponent().path == app.standardizedFileURL.deletingLastPathComponent().path else { return false }
        return FileManager.default.createFile(atPath: file.path, contents: nil)
    }

    /// The version that didn't start, once, when the script put this one back.
    public static func takeFailedUpdate(_ note: URL) -> String? {
        guard let text = try? String(contentsOf: note, encoding: .utf8) else { return nil }
        try? FileManager.default.removeItem(at: note)
        let version = text.trimmingCharacters(in: .whitespacesAndNewlines)
        return version.isEmpty ? nil : String(version.prefix(32))
    }

    @discardableResult
    static func run(_ program: String, _ arguments: [String]) -> Int32 {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: program)
        process.arguments = arguments
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        do { try process.run() } catch { return -1 }
        process.waitUntilExit()
        return process.terminationStatus
    }
}

/// A download that can be cancelled before it started, and reports how far it is.
private final class Download: @unchecked Sendable {
    private let lock = NSLock()
    private var task: URLSessionTask?
    private var cancelled = false
    private var watch: NSKeyValueObservation?

    func start(_ task: URLSessionDownloadTask, progress: @escaping @Sendable (Double) -> Void) {
        lock.withLock {
            self.task = task
            watch = task.progress.observe(\.fractionCompleted) { done, _ in progress(done.fractionCompleted) }
            task.resume()
            if cancelled { task.cancel() }
        }
    }

    func cancel() {
        lock.withLock {
            cancelled = true
            task?.cancel()
        }
    }

    func finish() {
        lock.withLock {
            watch?.invalidate()
            watch = nil
        }
    }
}
