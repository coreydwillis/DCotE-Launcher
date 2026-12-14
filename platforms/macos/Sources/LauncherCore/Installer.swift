import Foundation

/// Takes the game out of GOG's offline backup installer, a Windows program that can't run on a Mac.
/// innoextract, which comes with the launcher, reads the files in it without running it.
public enum Installer {
    /// Unpacks into a new folder in `games` and returns the game folder. Nothing is left behind when it fails or is cancelled.
    public static func unpack(_ installer: URL, with innoextract: URL, into games: URL,
                              progress: @escaping @Sendable (Double) -> Void) async throws -> URL {
        let fm = FileManager.default
        let work = games.appendingPathComponent(".DCoTE unpacking")
        try? fm.removeItem(at: work)
        try fm.createDirectory(at: work, withIntermediateDirectories: true)
        defer { try? fm.removeItem(at: work) }

        let result = try await Tool.run(innoextract, ["--extract", "--exclude-temp", "--progress=1", "--color=0",
                                                      "--output-dir", work.path, installer.path]) { text in
            if let percent = Tool.lastNumber(in: text, after: "%") { progress(min(percent / 100, 1)) }
        }
        guard result.status == 0 else {
            let lines = result.tail.split(whereSeparator: \.isNewline).map { $0.trimmingCharacters(in: .whitespaces) }
            throw LauncherError(lines.last { $0.lowercased().contains("error") } ?? t("mac_unpack_not_game"))
        }
        // GOG's installers have the game in a folder of their own, next to GOG's files
        guard let folder = GameFinder.gameFolders(work, depth: 3, skip: []).first else {
            throw LauncherError(t("mac_unpack_not_game"))
        }
        var target = games.appendingPathComponent("DCoTE")
        var number = 2
        while fm.fileExists(atPath: target.path) {
            target = games.appendingPathComponent("DCoTE \(number)")
            number += 1
        }
        try fm.moveItem(at: folder, to: target)
        return target
    }
}
