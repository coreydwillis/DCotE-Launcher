import CryptoKit
import Foundation

/// What the version check found out about a game folder. Mirrors Game.Check in src/common/Game.cs.
public struct GameCheck: Sendable {
    public var ok = false
    public var tested = false
    /// Engine/CoCMainWin32.exe is there, whatever its version
    public var exeFound = false
    public var largeAddressAware = false
    public var version = ""
    public var problems: [String] = []

    public init() {}
}

/// A copy of the game found on this Mac, and where.
public struct FoundGame: Identifiable, Sendable {
    public let id = UUID()
    public let folder: URL
    /// crossover, whisky, heroic, steam, wine, or manual
    public let runner: String
    public let check: GameCheck

    public init(folder: URL, runner: String, check: GameCheck) {
        self.folder = folder
        self.runner = runner
        self.check = check
    }
}

/// Finds the Windows game in CrossOver, Whisky, Heroic, Wine and Steam folders, and checks its version.
/// Nothing here changes the game.
public enum GameFinder {
    static var info: [String: Any] { Shared.json("game.json") }

    static var exePath: String { info["exe"] as? String ?? "Engine/CoCMainWin32.exe" }

    /// The file at a Windows-style relative path, matching names without regard to case, as Windows does.
    public static func findFile(_ folder: URL, _ relative: String) -> URL? {
        let fm = FileManager.default
        var current = folder
        for part in relative.replacingOccurrences(of: "\\", with: "/").split(separator: "/").map(String.init) {
            let exact = current.appendingPathComponent(part)
            if fm.fileExists(atPath: exact.path) {
                current = exact
                continue
            }
            guard let items = try? fm.contentsOfDirectory(atPath: current.path),
                  let match = items.first(where: { $0.lowercased() == part.lowercased() }) else {
                return nil
            }
            current = current.appendingPathComponent(match)
        }
        return current
    }

    /// The game folder for a folder the player chose: the folder itself, or the one above when it's Engine.
    public static func gameFolder(_ chosen: URL) -> URL {
        let parent = chosen.deletingLastPathComponent()
        return findFile(chosen, exePath) == nil && chosen.lastPathComponent.lowercased() == "engine" && findFile(parent, exePath) != nil
            ? parent : chosen
    }

    static func isDirectory(_ url: URL) -> Bool {
        var dir: ObjCBool = false
        return FileManager.default.fileExists(atPath: url.path, isDirectory: &dir) && dir.boolValue
    }

    // ---- version check ----------------------------------------------------------------------------------

    static func characteristicsOffset(_ b: [UInt8]) -> Int {
        guard b.count >= 0x40, b[0] == 0x4D, b[1] == 0x5A else { return -1 }
        let pe = Int(b[0x3C]) | Int(b[0x3D]) << 8 | Int(b[0x3E]) << 16 | Int(b[0x3F]) << 24
        guard pe > 0, pe + 0x18 <= b.count, b[pe] == 0x50, b[pe + 1] == 0x45 else { return -1 }
        return pe + 0x16
    }

    public static func isLargeAddressAware(_ b: [UInt8]) -> Bool {
        let at = characteristicsOffset(b)
        return at > 0 && b[at] & 0x20 != 0
    }

    /// SHA1 of the exe with the Large Address Aware bit cleared, so a patched exe matches its original.
    public static func normalizedSHA1(_ b: [UInt8]) -> String {
        var copy = b
        let at = characteristicsOffset(b)
        if at > 0 {
            copy[at] &= ~UInt8(0x20)
        }
        return Insecure.SHA1.hash(data: Data(copy)).map { String(format: "%02X", $0) }.joined()
    }

    static func pattern(_ text: String) -> [Int?] {
        text.split(separator: " ").map { $0 == "??" ? nil : Int($0, radix: 16) }
    }

    /// Index of the first match of a byte pattern with wildcards (nil), or -1.
    public static func find(_ b: [UInt8], _ p: [Int?]) -> Int {
        guard let first = p.firstIndex(where: { $0 != nil }), let anchorValue = p[first], p.count <= b.count else {
            return -1
        }
        let anchor = UInt8(anchorValue)
        let wanted = p.map { $0.map(UInt8.init) }
        return b.withUnsafeBufferPointer { buf -> Int in
            var i = 0
            let last = buf.count - wanted.count
            while i <= last {
                if buf[i + first] == anchor {
                    var j = 0
                    while j < wanted.count, wanted[j] == nil || buf[i + j] == wanted[j]! {
                        j += 1
                    }
                    if j == wanted.count {
                        return i
                    }
                }
                i += 1
            }
            return -1
        }
    }

    public static func check(_ folder: URL?) -> GameCheck {
        var c = GameCheck()
        guard let folder = folder, isDirectory(folder) else {
            c.problems.append(t("chk_nodir"))
            return c
        }
        guard let exeURL = findFile(folder, exePath), let data = try? Data(contentsOf: exeURL) else {
            c.problems.append(t("chk_missing", exePath))
            return c
        }
        c.exeFound = true
        let b = [UInt8](data)
        let signatures = info["signatures"] as? [String: [String]] ?? [:]
        for name in signatures.keys.sorted() where signatures[name]!.contains(where: { find(b, pattern($0)) < 0 }) {
            c.problems.append(t("chk_sig", name))
        }
        for required in info["required"] as? [String] ?? [] where findFile(folder, required) == nil {
            c.problems.append(t("chk_missing", required))
        }
        let tested = (info["tested"] as? [String: String])?[normalizedSHA1(b)]
        c.tested = tested != nil
        c.version = tested ?? "CoCMainWin32.exe (" + t("chk_unknown_build") + ")"
        c.largeAddressAware = isLargeAddressAware(b)
        c.ok = c.problems.isEmpty
        return c
    }

    // ---- search -----------------------------------------------------------------------------------------

    /// Folders matching a path from game.json: ~ is the home folder, * any one folder.
    static func expand(_ path: String, home: URL) -> [URL] {
        let full = path.hasPrefix("~") ? home.path + path.dropFirst() : path
        var results = [URL(fileURLWithPath: "/")]
        for part in full.split(separator: "/").map(String.init) {
            var next: [URL] = []
            for base in results {
                if part == "*" {
                    let items = (try? FileManager.default.contentsOfDirectory(atPath: base.path)) ?? []
                    next += items.sorted().map { base.appendingPathComponent($0) }.filter(isDirectory)
                } else {
                    next.append(base.appendingPathComponent(part))
                }
            }
            results = next
        }
        return results.filter(isDirectory)
    }

    /// Folders under root, at most depth levels down, that hold Engine/CoCMainWin32.exe.
    static func gameFolders(_ root: URL, depth: Int, skip: Set<String>) -> [URL] {
        var found: [URL] = []
        var stack: [(URL, Int)] = [(root, 0)]
        while let item = stack.popLast() {
            let (folder, level) = item
            if findFile(folder, exePath) != nil {
                found.append(folder)
                continue
            }
            guard level < depth,
                  let items = try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: [.isDirectoryKey, .isSymbolicLinkKey]) else {
                continue
            }
            for child in items.sorted(by: { $0.lastPathComponent > $1.lastPathComponent }) where !skip.contains(child.lastPathComponent) {
                let values = try? child.resourceValues(forKeys: [.isDirectoryKey, .isSymbolicLinkKey])
                if values?.isDirectory == true && values?.isSymbolicLink != true {
                    stack.append((child, level + 1))
                }
            }
        }
        return found
    }

    static func heroicPaths(_ installed: URL) -> [URL] {
        guard let data = try? Data(contentsOf: installed),
              let object = try? JSONSerialization.jsonObject(with: data) else { return [] }
        let entries = (object as? [String: Any])?["installed"] as? [[String: Any]] ?? object as? [[String: Any]] ?? []
        return entries.compactMap { ($0["install_path"] as? String).map { URL(fileURLWithPath: $0) } }
    }

    /// Every copy of the game found in the usual places, best first: usable and tested builds lead.
    public static func search(_ platform: String = "macos", home: URL = FileManager.default.homeDirectoryForCurrentUser) -> [FoundGame] {
        let places = (info["search"] as? [String: Any])?[platform] as? [[String: Any]] ?? []
        let skip = Set(info["skip"] as? [String] ?? [])
        var found: [FoundGame] = []
        var seen = Set<String>()

        func add(_ folder: URL, _ runner: String) {
            let key = folder.resolvingSymlinksInPath().standardizedFileURL.path
            guard !seen.contains(key) else { return }
            seen.insert(key)
            found.append(FoundGame(folder: folder, runner: runner, check: check(folder)))
        }

        for place in places {
            let runner = place["runner"] as? String ?? "wine"
            if let installed = place["installed"] as? String {
                let file = (installed as NSString).lastPathComponent
                for dir in expand((installed as NSString).deletingLastPathComponent, home: home) {
                    for path in heroicPaths(dir.appendingPathComponent(file)) where findFile(path, exePath) != nil {
                        add(path, runner)
                    }
                }
                continue
            }
            guard let path = place["path"] as? String else { continue }
            for root in expand(path, home: home) {
                for folder in gameFolders(root, depth: place["depth"] as? Int ?? 3, skip: skip) {
                    add(folder, runner)
                }
            }
        }
        return found.enumerated().sorted { a, b in
            let ka = (a.element.check.ok ? 0 : 1, a.element.check.tested ? 0 : 1, a.offset)
            let kb = (b.element.check.ok ? 0 : 1, b.element.check.tested ? 0 : 1, b.offset)
            return ka < kb
        }.map(\.element)
    }
}
