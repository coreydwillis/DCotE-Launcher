import Foundation

/// The Czech fan dub: the player's own download goes to mods/.VoicePacks/Czech in the game folder, as on Windows
/// (src/launcher/CzechDub.cs). The launcher neither has nor downloads it.
public enum CzechDub {
    public static func isAvailable(_ game: URL?) -> Bool {
        guard let game else { return false }
        return FileManager.default.fileExists(atPath: folder(game).appendingPathComponent(".imported").path)
    }

    static func folder(_ game: URL) -> URL { game.appendingPathComponent("mods/.VoicePacks/Czech") }

    /// Copies the dub's sounds from its .zip or its unpacked folder. False: the voices aren't in it. The dub that was there
    /// stays until the new one is complete.
    public static func add(_ source: URL, to game: URL) async throws -> Bool {
        let fm = FileManager.default
        let target = folder(game), packs = target.deletingLastPathComponent()
        try fm.createDirectory(at: packs, withIntermediateDirectories: true)
        let staged = packs.appendingPathComponent("Czech.import-" + UUID().uuidString)
        try fm.createDirectory(at: staged, withIntermediateDirectories: true)
        defer { try? fm.removeItem(at: staged) }

        var sounds = source
        if !GameFinder.isDirectory(source) {
            // unzip leaves out paths that point outside the folder
            let unpacked = staged.appendingPathComponent("zip")
            let result = try await Tool.run(URL(fileURLWithPath: "/usr/bin/unzip"),
                                            ["-q", "-o", "-C", source.path, "Pc Sound/*", "-d", unpacked.path]) { _ in }
            if result.status == 11 { return false }   // nothing with that name
            guard result.status <= 1 else {
                throw LauncherError(result.tail.trimmingCharacters(in: .whitespacesAndNewlines))
            }
            sounds = unpacked
        }
        sounds = GameFinder.findFile(sounds, "Pc Sound") ?? sounds
        let found = try await Task.detached { [sounds] in try copy(from: sounds, to: staged.appendingPathComponent("Czech/Pc Sound")) }.value
        guard ["voice/global/", "voice/01_house/"].allSatisfy({ part in found.contains { $0.hasPrefix(part) } }) else { return false }

        let new = staged.appendingPathComponent("Czech"), before = staged.appendingPathComponent("previous")
        try Data().write(to: new.appendingPathComponent(".imported"))   // the game looks for it
        if fm.fileExists(atPath: target.path) { try fm.moveItem(at: target, to: before) }
        do {
            try fm.moveItem(at: new, to: target)
        } catch {
            if fm.fileExists(atPath: before.path) { try? fm.moveItem(at: before, to: target) }
            throw error
        }
        return true
    }

    private static func copy(from sounds: URL, to target: URL) throws -> Set<String> {
        let fm = FileManager.default
        let pattern = #"^(Voice|SFX|Music)/([A-Za-z0-9_ !'-]+/)*[A-Za-z0-9_ !'.-]+\.ogg\z"#
        var found = Set<String>()
        guard let files = fm.enumerator(atPath: sounds.path) else { return found }
        for case let relative as String in files {
            try Task.checkCancellation()
            guard files.fileAttributes?[.type] as? FileAttributeType == .typeRegular,
                  relative.range(of: pattern, options: [.regularExpression, .caseInsensitive]) != nil else { continue }
            let file = sounds.appendingPathComponent(relative)
            let handle = try FileHandle(forReadingFrom: file)
            defer { try? handle.close() }
            guard try handle.read(upToCount: 4) == Data("OggS".utf8), found.insert(relative.lowercased()).inserted else {
                throw LauncherError(relative)
            }
            let to = target.appendingPathComponent(relative)
            try fm.createDirectory(at: to.deletingLastPathComponent(), withIntermediateDirectories: true)
            try fm.copyItem(at: file, to: to)
        }
        return found
    }
}
