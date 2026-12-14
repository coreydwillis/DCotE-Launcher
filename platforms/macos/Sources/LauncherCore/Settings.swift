import Foundation

/// The settings of the macOS version of the game, named as in its settings file (coc_enh_keys in DCoTE Recomp's enhance.c).
public enum Setting: String, CaseIterable, Sendable {
    case antiAliasing = "anti_aliasing"
    case fieldOfView = "field_of_view"
    case globalIllumination = "global_illumination"
    case ambientOcclusion = "ambient_occlusion"
    case contactShadows = "contact_shadows"
    case characterShadows = "sharp_character_shadows"
    case bloom
    case toneMapping = "tone_mapping"
    case hdr
    /// 0 is the game's film grain, 1 turns it off
    case filmGrainOff = "film_grain"
    case headphones = "headphone_audio"
    case rawMouse = "raw_mouse_input"
    case subtitleSize = "subtitle_size"
    case sanityEffects = "sanity_effects"
    case skipIntro = "skip_intro"

    /// Values go from 0 to this. The default of each one is 0, the game's own look.
    public var maximum: Int {
        switch self {
        case .antiAliasing: return 8
        case .fieldOfView, .subtitleSize, .sanityEffects: return 4
        case .globalIllumination, .ambientOcclusion, .bloom: return 3
        default: return 1
        }
    }
}

/// The values in the settings file: one "key=value" on each line, and comments that start with #.
/// The game's own menus write the same file.
public struct GameSettings: Equatable, Sendable {
    private var values: [Setting: Int] = [:]

    public init() {}

    /// Lines that aren't a setting, or have a value out of range, are passed over, as the game does.
    public init(text: String) {
        for line in text.split(whereSeparator: \.isNewline) {
            if let (key, value) = Self.parse(line), let setting = Setting(rawValue: key),
               let number = Int(value), (0...setting.maximum).contains(number) {
                values[setting] = number
            }
        }
    }

    public subscript(setting: Setting) -> Int {
        get { values[setting] ?? 0 }
        set { values[setting] = min(max(newValue, 0), setting.maximum) }
    }

    private static func parse(_ line: Substring) -> (String, String)? {
        let line = line.trimmingCharacters(in: .whitespaces)
        guard !line.hasPrefix("#"), let equals = line.firstIndex(of: "=") else { return nil }
        return (String(line[..<equals]), String(line[line.index(after: equals)...]))
    }

    /// The file's text with some settings changed. Every other line stays, such as the HDR calibration.
    static func text(_ old: String, changing settings: [Setting: Int]) -> String {
        var left = settings
        var lines = old.split(whereSeparator: \.isNewline).compactMap { line -> String? in
            guard let (key, _) = parse(line), let setting = Setting(rawValue: key), settings[setting] != nil else {
                return String(line)
            }
            // a key that is there twice is written once
            return left.removeValue(forKey: setting).map { "\(key)=\($0)" }
        }
        lines += left.sorted { $0.key.rawValue < $1.key.rawValue }.map { "\($0.key.rawValue)=\($0.value)" }
        return lines.joined(separator: "\n") + "\n"
    }

    // ---- the file ----

    private static func read(_ file: URL) throws -> String {
        do {
            return try String(contentsOf: file, encoding: .utf8)
        } catch CocoaError.fileReadNoSuchFile {
            return ""
        }
    }

    public static func load(_ file: URL) throws -> GameSettings {
        GameSettings(text: try read(file))
    }

    /// Changes only the given settings. The file is read again first, because the game may have written it.
    @discardableResult
    public static func change(_ settings: [Setting: Int], in file: URL) throws -> GameSettings {
        let changed = text(try read(file), changing: settings)
        try FileManager.default.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try Data(changed.utf8).write(to: file, options: .atomic)
        return GameSettings(text: changed)
    }
}
