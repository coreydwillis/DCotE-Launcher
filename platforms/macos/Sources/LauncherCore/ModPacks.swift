import CryptoKit
import Foundation

/// A mod pack in the game's mods/ModPacks folder. dcotemod turns packs on and applies them. Only addBuiltIn writes here.
/// The format is described in DCoTE Mod Studio's docs/mod-packs.md; src/common/ModPacks.cs reads it on Windows.
public struct ModPack: Identifiable, Sendable {
    public var id: String
    public var name: String
    public var version = ""
    public var author = ""
    public var description = ""
    public var attribution = ""
    public var newGame = false
    public var aiArt = ""
    public var aiNote = ""
    public var tags: [String] = []
    public var changes: [String] = []
    public var enabled = false
    public var counts: [String: Int] = [:]
    public var broken = ""
    /// The files that the pack replaces, and the settings that it changes, for overlaps
    public var files: [String] = []
    public var settings: [String] = []
    /// What packs that are on change too, with the name of the pack whose change is used
    public var fileOverlaps: [String] = []
    public var settingOverlaps: [String] = []

    public init(id: String, name: String) {
        self.id = id
        self.name = name
    }

    /// What the pack changes, as the Windows list shows it: "2 scripts, 1 setting".
    public func summary() -> String {
        if !broken.isEmpty { return t("mods_broken") }
        let kinds = [("scripts", "mods_script", "mods_scripts"), ("settings", "mods_setting", "mods_settings"),
                     ("levels", "mods_level", "mods_levels"), ("text", "mods_textline", "mods_textlines"),
                     ("files", "mods_file", "mods_files")]
        return kinds.compactMap { key, one, many -> String? in
            let n = counts[key] ?? 0
            return n == 0 ? nil : n == 1 ? t(one) : t(many, n)
        }.joined(separator: ", ")
    }

    public func details() -> String {
        var head = name + (version.isEmpty ? "" : " " + version)
        if !author.isEmpty { head += "  ·  " + t("mods_by", author) }
        var lines = [head]
        if !broken.isEmpty { return (lines + [broken]).joined(separator: "\n") }
        if !description.isEmpty { lines.append(description) }
        if newGame { lines.append(t("mods_newgame")) }
        lines.append("")
        lines.append(t(aiArt == "yes" ? "mods_ai_yes" : aiArt == "no" ? "mods_ai_no" : "mods_ai_unknown"))
        if !aiNote.isEmpty { lines.append(t("mods_ai_note", aiNote)) }
        if !tags.isEmpty { lines.append(t("mods_tags", tags.joined(separator: ", "))) }
        if !attribution.isEmpty { lines += ["", t("mods_credits"), attribution] }
        if !changes.isEmpty { lines += ["", t("mods_changes")] + changes.map { "  " + $0 } }
        if !fileOverlaps.isEmpty { lines += ["", t("mods_overlap")] + fileOverlaps.map { "  " + $0 } }
        if !settingOverlaps.isEmpty { lines += ["", t("mods_setting_overlap")] + settingOverlaps.map { "  " + $0 } }
        return lines.joined(separator: "\n")
    }
}

public enum ModPackReader {
    /// The ID of the pack in a zip: its modpack.json is at the top or in one folder.
    public static func id(inZip zip: URL) -> String? {
        for path in ["modpack.json", "*/modpack.json"] {
            let process = Process(), pipe = Pipe()
            process.executableURL = URL(fileURLWithPath: "/usr/bin/unzip")
            process.arguments = ["-p", zip.path, path]
            process.standardInput = FileHandle.nullDevice    // else it can ask for a password
            process.standardOutput = pipe
            process.standardError = FileHandle.nullDevice
            guard (try? process.run()) != nil else { return nil }
            // a small zip can unpack to far more than the memory
            var data = Data()
            while data.count <= 4 << 20, let part = try? pipe.fileHandleForReading.read(upToCount: 1 << 16), !part.isEmpty { data += part }
            if data.count > 4 << 20 { process.terminate() }
            process.waitUntilExit()
            if data.count <= 4 << 20, let doc = try? JSONSerialization.jsonObject(with: data) as? [String: Any], let id = doc["id"] as? String { return id }
        }
        return nil
    }

    static func normalizeAI(_ value: Any?) -> String {
        let v = "\(value ?? "")".trimmingCharacters(in: .whitespaces).lowercased()
        if ["yes", "y", "true", "1"].contains(v) { return "yes" }
        if ["no", "n", "false", "0"].contains(v) { return "no" }
        return ""
    }

    /// The files in the folder, as paths in it.
    static func files(_ folder: URL) -> [String] {
        guard let e = FileManager.default.enumerator(atPath: folder.path) else { return [] }
        var files: [String] = []
        while let path = e.nextObject() as? String {
            let hidden = path.hasPrefix(".") || path.hasSuffix("/.DS_Store")
            if !hidden, e.fileAttributes?[.type] as? FileAttributeType == .typeRegular { files.append(path) }
        }
        return files.sorted()
    }

    /// Fills in the overlaps of the packs that are on: the last one in the order supplies the file or the setting.
    static func findOverlaps(_ packs: inout [ModPack], _ changes: KeyPath<ModPack, [String]>, _ overlaps: WritableKeyPath<ModPack, [String]>) {
        var owners: [String: [Int]] = [:], shown: [String: String] = [:]
        for i in packs.indices where packs[i].enabled && packs[i].broken.isEmpty {
            for path in packs[i][keyPath: changes] {
                let key = path.lowercased()
                if owners[key]?.last != i { owners[key, default: []].append(i) }
                if shown[key] == nil { shown[key] = path }
            }
        }
        for (key, indices) in owners.sorted(by: { $0.key < $1.key }) where indices.count > 1 {
            let line = t("mods_overlap_winner", shown[key] ?? key, packs[indices[indices.count - 1]].name)
            for i in indices { packs[i][keyPath: overlaps].append(line) }
        }
    }

    public static func read(_ folder: URL) -> ModPack {
        var pack = ModPack(id: folder.lastPathComponent, name: folder.lastPathComponent)
        guard let data = try? Data(contentsOf: folder.appendingPathComponent("modpack.json")),
              let doc = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            pack.broken = "modpack.json can't be read."
            return pack
        }
        func text(_ key: String) -> String { doc[key].map { "\($0)" } ?? "" }
        pack.id = doc["id"] as? String ?? pack.id
        pack.name = doc["name"] as? String ?? pack.name
        pack.version = text("version")
        pack.author = text("author")
        pack.description = text("description")
        pack.attribution = text("attribution")
        pack.newGame = doc["new_game"] as? Bool ?? false
        pack.aiArt = normalizeAI(doc["ai_art"])
        pack.aiNote = text("ai_note")
        pack.tags = (doc["tags"] as? [Any] ?? []).map { "\($0)" }
        pack.changes = (doc["changes"] as? [Any] ?? []).map { "\($0)" }
        let settings = doc["settings"] as? [[String: Any]] ?? []
        pack.files = files(folder.appendingPathComponent("files"))
        pack.settings = settings.flatMap { edit -> [String] in
            var xml = edit["xml"] as? String ?? "settings"
            if xml.lowercased().hasSuffix(".xml") { xml.removeLast(4) }
            let paths = (edit["values"] as? [String: Any]).map { $0.keys.sorted() } ?? [edit["path"] as? String ?? ""]
            return paths.map { "Settings/\(xml).xml / " + $0.replacingOccurrences(of: "\\", with: "/").trimmingCharacters(in: CharacterSet(charactersIn: "/")) }
        }
        pack.counts = [
            "scripts": (doc["scripts"] as? [Any])?.count ?? 0,
            "settings": settings.reduce(0) { $0 + max(1, ($1["values"] as? [String: Any])?.count ?? 0) },
            "levels": (doc["levels"] as? [String: Any])?.count ?? 0,
            "text": (doc["text"] as? [String: Any])?.count ?? 0,
            "files": pack.files.count,
        ]
        return pack
    }

    /// Puts the launcher's own packs, turned off, in the game's mods/ModPacks folder. Each one only once: a pack that the
    /// player edited or deleted stays that way, and an unedited one of an earlier launcher is updated. The list of the added ones is in the folder, so a new copy of the game gets
    /// them. A folder that can't be changed goes without them.
    public static func addBuiltIn(_ game: URL) {
        let fm = FileManager.default, source = Shared.builtInPacks
        let folder = GameFinder.findFile(game, "mods/ModPacks")
            ?? (GameFinder.findFile(game, "mods") ?? game.appendingPathComponent("mods")).appendingPathComponent("ModPacks")
        updateBuiltIn(source, folder)
        let addedFile = folder.appendingPathComponent(".built-in")
        let added = (try? String(contentsOf: addedFile, encoding: .utf8))?.split(whereSeparator: \.isWhitespace).map(String.init) ?? []
        let new = ((try? fm.contentsOfDirectory(atPath: source.path)) ?? []).sorted().filter {
            !added.contains($0) && fm.fileExists(atPath: source.appendingPathComponent("\($0)/modpack.json").path)
        }
        guard !new.isEmpty else { return }
        do {
            try fm.createDirectory(at: folder, withIntermediateDirectories: true)
            for name in new where GameFinder.findFile(folder, name) == nil {
                try fm.copyItem(at: source.appendingPathComponent(name), to: folder.appendingPathComponent(name))
            }
            try ((added + new).joined(separator: "\n") + "\n").write(to: addedFile, atomically: true, encoding: .utf8)
        } catch {}
    }

    private static func updateBuiltIn(_ source: URL, _ folder: URL) {
        let known = Shared.json("game.json")["oldPacks"] as? [String] ?? []
        for name in (try? FileManager.default.contentsOfDirectory(atPath: source.path)) ?? [] {
            guard let old = GameFinder.findFile(folder, name + "/modpack.json"), let new = try? Data(contentsOf: source.appendingPathComponent("\(name)/modpack.json")),
                  let text = try? String(contentsOf: old, encoding: .utf8) else { continue }
            let plain = text.replacingOccurrences(of: "\r\n", with: "\n").trimmingCharacters(in: .whitespacesAndNewlines)
            let hash = SHA256.hash(data: Data(plain.utf8)).map { String(format: "%02X", $0) }.joined()
            if known.contains(hash) { try? new.write(to: old, options: .atomic) }
        }
    }

    /// The game's mod packs: first in the saved order, then the rest by name.
    public static func list(_ game: URL?) -> [ModPack] {
        guard let game = game else { return [] }
        let info = Shared.json("game.json")
        guard let dir = GameFinder.findFile(game, info["modPacks"] as? String ?? "mods/ModPacks"),
              let items = try? FileManager.default.contentsOfDirectory(at: dir, includingPropertiesForKeys: nil) else {
            return []
        }
        var packs = items
            .filter { FileManager.default.fileExists(atPath: $0.appendingPathComponent("modpack.json").path) }
            .sorted { $0.lastPathComponent.lowercased() < $1.lastPathComponent.lowercased() }
            .map(read)
        var enabled = Set<String>()
        var order: [String] = []
        if let state = GameFinder.findFile(game, info["modState"] as? String ?? "mods/ModPacks/modpacks.json"),
           let data = try? Data(contentsOf: state),
           let doc = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
            enabled = Set((doc["enabled"] as? [Any] ?? []).map { "\($0)" })
            order = (doc["order"] as? [Any] ?? []).map { "\($0)" }
        }
        for i in packs.indices { packs[i].enabled = enabled.contains(packs[i].id) }
        let rank = Dictionary(order.enumerated().map { ($1, $0) }, uniquingKeysWith: { a, _ in a })
        packs.sort { a, b in
            let ra = rank[a.id] ?? rank.count, rb = rank[b.id] ?? rank.count
            return ra != rb ? ra < rb : a.name.lowercased() < b.name.lowercased()
        }
        findOverlaps(&packs, \.files, \.fileOverlaps)
        findOverlaps(&packs, \.settings, \.settingOverlaps)
        return packs
    }

    private static func statePaths(_ gameFolder: URL) -> (state: URL, backup: URL) {
        let rel = Shared.json("game.json")["modState"] as? String ?? "mods/ModPacks/modpacks.json"
        let state = GameFinder.findFile(gameFolder, rel) ?? gameFolder.appendingPathComponent(rel)
        let backup = state.deletingLastPathComponent().appendingPathComponent("modpacks.mp-backup.json")
        return (state, backup)
    }

    /// Temporarily disables all enabled mod packs in modpacks.json while keeping a backup so the player's
    /// mod selection is restored right after dcotemod clears applied files.
    @discardableResult
    public static func suspend(_ gameFolder: URL) -> Bool {
        let paths = statePaths(gameFolder)
        let fm = FileManager.default
        guard fm.fileExists(atPath: paths.state.path),
              let raw = try? Data(contentsOf: paths.state) else { return false }
        if !fm.fileExists(atPath: paths.backup.path) {
            try? raw.write(to: paths.backup, options: .atomic)
        }
        var doc = (try? JSONSerialization.jsonObject(with: raw) as? [String: Any]) ?? [:]
        doc["enabled"] = [String]()
        guard let updated = try? JSONSerialization.data(withJSONObject: doc, options: [.prettyPrinted, .sortedKeys]) else {
            return false
        }
        return (try? updated.write(to: paths.state, options: .atomic)) != nil
    }

    /// Restores modpacks.json from a multiplayer backup if one exists. Safe to call on startup for crash recovery.
    @discardableResult
    public static func restore(_ gameFolder: URL) -> Bool {
        let paths = statePaths(gameFolder)
        let fm = FileManager.default
        guard fm.fileExists(atPath: paths.backup.path) else { return false }
        do {
            _ = try fm.replaceItemAt(paths.state, withItemAt: paths.backup)
            return true
        } catch {
            try? fm.removeItem(at: paths.state)
            return (try? fm.moveItem(at: paths.backup, to: paths.state)) != nil
        }
    }
}
