import Foundation

/// The data shared with the Linux launcher: platforms/shared/*.json.
public enum Shared {
    /// DCOTE_SHARED wins (tests); then the copy inside the app bundle; then platforms/shared in a checkout.
    public static let directory: URL = {
        let fm = FileManager.default
        if let env = ProcessInfo.processInfo.environment["DCOTE_SHARED"] {
            return URL(fileURLWithPath: env)
        }
        if let bundled = Bundle.main.resourceURL?.appendingPathComponent("shared"),
           fm.fileExists(atPath: bundled.appendingPathComponent("strings.json").path) {
            return bundled
        }
        // platforms/macos/Sources/LauncherCore/Shared.swift -> platforms/shared
        return URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent()
            .deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("shared")
    }()

    private static let lock = NSLock()
    nonisolated(unsafe) private static var cache: [String: [String: Any]] = [:]

    public static func json(_ name: String) -> [String: Any] {
        lock.lock()
        defer { lock.unlock() }
        if let cached = cache[name] {
            return cached
        }
        let url = directory.appendingPathComponent(name)
        guard let data = try? Data(contentsOf: url),
              let object = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            return [:]
        }
        cache[name] = object
        return object
    }
}

/// Name, version and links (product.json).
public enum Product {
    public static func value(_ key: String) -> String {
        Shared.json("product.json")[key] as? String ?? ""
    }

    public static func url(_ key: String) -> URL {
        URL(string: value(key)) ?? URL(string: "https://github.com/coreydwillis/DCotE-Launcher")!
    }
}

/// A text from strings.json, with {0}, {1} ... filled in. English only for now.
public func t(_ key: String, _ args: Any...) -> String {
    let table = Shared.json("strings.json")["en"] as? [String: Any] ?? [:]
    var text = table[key] as? String ?? key
    for (index, arg) in args.enumerated() {
        text = text.replacingOccurrences(of: "{\(index)}", with: "\(arg)")
    }
    return text
}
