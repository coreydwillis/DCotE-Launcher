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

    /// The mod packs that come with the launcher: in the app's shared data, or the repository's payload/mods.
    public static let builtInPacks: URL = {
        let bundled = directory.appendingPathComponent("ModPacks")
        return FileManager.default.fileExists(atPath: bundled.path) ? bundled
            : directory.deletingLastPathComponent().deletingLastPathComponent().appendingPathComponent("payload/mods/ModPacks")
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

/// The languages of the launcher, the same as on Windows.
public enum Language {
    public static let all: [(code: String, name: String)] = [
        ("de", "Deutsch"), ("en", "English"), ("es", "Español"), ("fr", "Français"), ("ja", "日本語"), ("cs", "Čeština"),
    ]

    private static let lock = NSLock()
    nonisolated(unsafe) private static var code = automatic

    /// The first language of the Mac that the launcher has
    public static var automatic: String {
        let codes = Set(all.map(\.code))
        return Locale.preferredLanguages.lazy.map { String($0.prefix(2)) }.first(where: codes.contains) ?? "en"
    }

    public static var current: String { lock.withLock { code } }

    /// nil: the language of the Mac
    public static func choose(_ new: String?) {
        lock.withLock { code = new.flatMap { c in all.contains { $0.code == c } ? c : nil } ?? automatic }
    }
}

/// A text from strings.json, with {0}, {1} ... filled in.
public func t(_ key: String, _ args: Any...) -> String {
    let texts = Shared.json("strings.json")
    func text(in language: String) -> String? { (texts[language] as? [String: Any])?[key] as? String }
    var text = text(in: Language.current) ?? text(in: "en") ?? key
    for (index, arg) in args.enumerated() {
        text = text.replacingOccurrences(of: "{\(index)}", with: "\(arg)")
    }
    return text
}
