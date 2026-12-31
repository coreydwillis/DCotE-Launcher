import AppKit
import LauncherCore

/// DCoTE Recomp, the macOS version of the game's program, in the launcher's Contents/Helpers.
enum Recomp {
    static let helpers = Bundle.main.bundleURL.appending(path: "Contents/Helpers")
    static let innoextract = helpers.appending(path: "innoextract")
    static let bundle = helpers.appending(path: "DCoTE Recomp.app")
    static let program = bundle.appending(path: "Contents/MacOS/DCoTERecomp")

    static var included: Bool { FileManager.default.isExecutableFile(atPath: program.path) }
    /// Multiplayer preview: the session file the game reads at its start (mp_game.h in DCoTE Recomp). It goes
    /// straight into 01 House, hosting or joining. See docs/multiplayer.md.
    static let multiplayerPort = 39741

    /// difficulty: the host's, 1 easy to 4 mythos; players who join get it from the host. allowMods: when off,
    /// everyone's mod packs are turned off while in multiplayer.
    static func multiplayerSession(role: String, name: String, address: String, difficulty: Int = 2,
                                   friendlyFire: Bool = false, coopEnemies: Bool = false,
                                   level: String = "01_HOUSE", mode: String = "coop",
                                   allowMods: Bool = false, modsActive: Bool = false, room: String = "",
                                   server: String = "", listed: Bool = false, roomName: String = "",
                                   weaponSet: String = "default", scoreLimit: Int = 0,
                                   timeLimit: Int = 0, lives: Int = 0,
                                   port: Int = multiplayerPort, coopSlot: Int = 0) -> String {
        var clean = String(name.trimmingCharacters(in: .whitespaces).unicodeScalars
            .filter { (32...126).contains($0.value) && $0 != "=" }.map(Character.init).prefix(23))
        if clean.isEmpty { clean = "Player" }
        let safeLevel = level.range(of: #"^[A-Z0-9_]{1,23}$"#, options: .regularExpression) != nil ? level : "01_HOUSE"
        let safeMode = HostCheck.modes.contains { $0.id == mode } ? mode : "coop"
        let safeWeapon = HostCheck.weaponSets.contains { $0.id == weaponSet } ? weaponSet : "default"
        let safePort = (1024...65535).contains(port) ? port : multiplayerPort
        let cleanName = String(roomName.trimmingCharacters(in: .whitespaces).unicodeScalars
            .filter { (32...126).contains($0.value) && $0 != "=" && $0 != "|" }.map(Character.init).prefix(48))
        var lines = ["role=\(role)"]
        if !room.isEmpty, !server.isEmpty {
            // PsyNet (#244): the room code on the server, in place of an address
            lines += ["relay=\(server)", "room=\(room)"]
            if role == "host" {
                lines.append("listed=\(listed ? 1 : 0)")
            }
        } else if role == "join" { lines.append("address=\(address)") }
        lines += ["port=\(safePort)", "name=\(clean)", "level=\(safeLevel)", "mode=\(safeMode)",
                  "mods_active=\(modsActive ? 1 : 0)"]
        if role == "host" {
            if !cleanName.isEmpty { lines.append("server_name=\(cleanName)") }
            lines.append("difficulty=\((1...4).contains(difficulty) ? difficulty : 2)")
            lines.append("allow_mods=\(allowMods ? 1 : 0)")
            lines.append("friendly_fire=\(friendlyFire ? 1 : 0)")
            lines.append("coop_enemies=\(coopEnemies ? 1 : 0)")
            if safeMode == "coop", (1...3).contains(coopSlot) { lines.append("coop_slot=\(coopSlot)") }
            if safeWeapon != "default" { lines.append("weapon_set=\(safeWeapon)") }
            if HostCheck.scoreLimitModes.contains(safeMode), scoreLimit > 0 { lines.append("score_limit=\(scoreLimit)") }
            if safeMode != "coop", safeMode != "last_stand", timeLimit > 0 { lines.append("time_limit=\(timeLimit)") }
            if safeMode == "elimination", lives > 0 { lines.append("lives=\(lives)") }
        }
        lines.append("created=\(Int(Date().timeIntervalSince1970))")
        return lines.joined(separator: "\n") + "\n"
    }

    static func coopSaveSlotLabels(folder: URL?) -> [(slot: Int, label: String)] {
        var out: [(slot: Int, label: String)] = [(0, "New (unsaved)")]
        let fmt = DateFormatter()
        fmt.dateFormat = "yyyy-MM-dd"
        fmt.timeZone = TimeZone(secondsFromGMT: 0)
        for slot in 1...3 {
            var label = "Slot \(slot) (empty)"
            if let path = folder?.appending(path: "coop-slot\(slot).save"),
               FileManager.default.fileExists(atPath: path.path) {
                guard let text = try? String(contentsOf: path, encoding: .utf8) else {
                    out.append((slot, "Slot \(slot) (unreadable)"))
                    continue
                }
                let lines = text.split(whereSeparator: \.isNewline).map(String.init)
                if lines.first == "DCOTECOOPSAVE1" {
                    var info: [String: String] = [:]
                    for ln in lines.dropFirst() where ln.contains("=") && !ln.contains("\t") {
                        let pair = ln.split(separator: "=", maxSplits: 1).map(String.init)
                        if pair.count == 2 { info[pair[0]] = pair[1] }
                    }
                    let lvl = info["level"] ?? ""
                    let ts = Int64(info["saved_at"] ?? "") ?? 0
                    let when = (ts > 0 && ts <= 253_402_300_799) ? fmt.string(from: Date(timeIntervalSince1970: TimeInterval(ts))) : ""
                    if !lvl.isEmpty, !when.isEmpty { label = "Slot \(slot) (\(lvl), \(when))" }
                    else if !lvl.isEmpty { label = "Slot \(slot) (\(lvl))" }
                    else { label = "Slot \(slot) (saved)" }
                } else {
                    label = "Slot \(slot) (unreadable)"
                }
            }
            out.append((slot, label))
        }
        return out
    }

    /// This Mac's IPv4 addresses on its networks, for the host to tell the others.
    static func localAddresses() -> [String] {
        var found: [String] = []
        var list: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&list) == 0, let first = list else { return [] }
        defer { freeifaddrs(list) }
        for entry in sequence(first: first, next: { $0.pointee.ifa_next }) {
            let flags = Int32(entry.pointee.ifa_flags)
            guard let addr = entry.pointee.ifa_addr, addr.pointee.sa_family == UInt8(AF_INET),
                  flags & IFF_UP != 0, flags & IFF_LOOPBACK == 0 else { continue }
            var host = [CChar](repeating: 0, count: Int(NI_MAXHOST))
            if getnameinfo(addr, socklen_t(addr.pointee.sa_len), &host, socklen_t(host.count), nil, 0, NI_NUMERICHOST) == 0 {
                let text = String(cString: host)
                if !text.hasPrefix("169.254."), !found.contains(text) { found.append(text) }
            }
        }
        return found
    }

    static var version: String {
        Bundle(url: bundle)?.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
    }

    /// The game runs (from inside the launcher's app, so the launcher can't be replaced now).
    @MainActor
    static var isRunning: Bool {
        guard let id = Bundle(url: bundle)?.bundleIdentifier else { return false }
        return NSRunningApplication.runningApplications(withBundleIdentifier: id).contains { !$0.isTerminated }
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
    /// session: a multiplayer session (multiplayerSession), or nil: a session left from an earlier start is deleted.
    static func start(_ game: URL, session: String? = nil, ended: @escaping @MainActor @Sendable () -> Void) throws {
        let engine = game.appending(path: "Engine")
        try? FileManager.default.removeItem(at: engine.appending(path: "multiplayer-status.txt"))
        if let session {
            try session.write(to: engine.appending(path: "multiplayer-session.txt"), atomically: true, encoding: .utf8)
        } else {
            try? FileManager.default.removeItem(at: engine.appending(path: "multiplayer-session.txt"))
        }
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
