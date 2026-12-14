import Foundation

/// One input: keyboard (DirectInput key code) or mouse (2 and 5 the wheel, 6 to 9 the buttons).
public struct GameKey: Hashable, Sendable {
    public static let wheelDown = GameKey(keyboard: false, code: 2), wheelUp = GameKey(keyboard: false, code: 5)
    public static let mouseLeft = GameKey(keyboard: false, code: 6), mouseRight = GameKey(keyboard: false, code: 7)
    public static let mouseMiddle = GameKey(keyboard: false, code: 8)
    /// No key: keyboard code 0, which the game never sees as pressed.
    public static let none = GameKey(keyboard: true, code: 0)

    public var keyboard: Bool
    public var code: Int

    public init(keyboard: Bool, code: Int) {
        self.keyboard = keyboard
        self.code = code
    }

    /// The names of keys that don't type a character, and what the US layout has for the others.
    private static let names: [Int: String] = [
        0x01: "Esc", 0x0F: "Tab", 0x1C: "Return", 0x1D: "Control", 0x2A: "Shift", 0x36: "Right Shift", 0x38: "Option",
        0x3A: "Caps Lock", 0x57: "F11", 0x58: "F12", 0x9C: "Enter", 0x9D: "Right Control", 0xB8: "Right Option",
        0xC7: "Home", 0xC8: "↑", 0xC9: "Page Up", 0xCB: "←", 0xCD: "→", 0xCF: "End", 0xD0: "↓", 0xD1: "Page Down", 0xD3: "Forward Delete",
        0x02: "1", 0x03: "2", 0x04: "3", 0x05: "4", 0x06: "5", 0x07: "6", 0x08: "7", 0x09: "8", 0x0A: "9", 0x0B: "0", 0x0C: "-", 0x0D: "=",
        0x10: "Q", 0x11: "W", 0x12: "E", 0x13: "R", 0x14: "T", 0x15: "Y", 0x16: "U", 0x17: "I", 0x18: "O", 0x19: "P", 0x1A: "[", 0x1B: "]",
        0x1E: "A", 0x1F: "S", 0x20: "D", 0x21: "F", 0x22: "G", 0x23: "H", 0x24: "J", 0x25: "K", 0x26: "L", 0x27: ";", 0x28: "'", 0x29: "`",
        0x2B: "\\", 0x2C: "Z", 0x2D: "X", 0x2E: "C", 0x2F: "V", 0x30: "B", 0x31: "N", 0x32: "M", 0x33: ",", 0x34: ".", 0x35: "/", 0x56: "§",
    ]

    /// typed: the character that a key types in the keyboard layout of the Mac, if it has one
    public func name(typed: (Int) -> String? = { _ in nil }) -> String {
        guard keyboard else {
            switch code {
            case 2: return t("key_wheel_down")
            case 5: return t("key_wheel_up")
            case 6: return t("key_mouse_l")
            case 7: return t("key_mouse_r")
            case 8: return t("key_mouse_m")
            case 9: return t("key_mouse_4")
            default: return t("key_mouse_axis", code)
            }
        }
        switch code {
        case 0: return t("key_none")
        case 0x0E: return t("key_backspace")
        case 0x39: return t("key_space")
        case 0x3B...0x44: return "F\(code - 0x3A)"
        default: return typed(code) ?? Self.names[code] ?? String(format: "#%02X", code)
        }
    }
}

/// A line of the game's key configuration menu. Some actions have two entries, for a press and for holding the key.
public struct GameAction: Identifiable, Hashable, Sendable {
    public let id: String
    let textIDs: [Int]

    public var name: String { t("act_" + id) }

    /// The 18 lines of the menu, in its order.
    public static let all: [GameAction] = [
        ("fwd", [400]), ("back", [401]), ("left", [402]), ("right", [403]), ("crouch", [410]), ("jump", [408]), ("sneak", [526, 596]),
        ("leanl", [416]), ("leanr", [417]), ("look", [595]), ("action", [418]), ("inv", [586]), ("heal", [585]), ("skip", [566]),
        ("aim", [411, 412]), ("fire", [413, 510]), ("reload", [424]), ("weapon", [605]),
    ].map { GameAction(id: $0.0, textIDs: $0.1) }
}

/// The game's options, Bethesda/Call of Cthulhu/Options/Configuration.Data in the data folder: a header, the settings block
/// (mouse slider at 0x31, invert mouse at 0x35, subtitles at 0x45) and one 17-byte record for each binding. Only the bindings,
/// invert mouse and subtitles are changed here. src/common/GameOptions.cs does the same on Windows.
public struct GameOptions: Equatable, Sendable {
    private static let invertAt = 0x35, subtitlesAt = 0x45, blockStart = 0x24, blockEnd = 0x59, recordSize = 17

    private(set) var bytes: [UInt8]
    private let records: [Int]

    /// The record of an action: its number, device, key code, flags and text ID.
    private static func number(_ b: [UInt8], _ at: Int) -> Int {
        Int(UInt32(b[at]) | UInt32(b[at + 1]) << 8 | UInt32(b[at + 2]) << 16 | UInt32(b[at + 3]) << 24)
    }

    private static func isRecord(_ b: [UInt8], _ at: Int) -> Bool {
        at >= 8 && at + recordSize <= b.count && b[at + 4] <= 2 && (100..<2000).contains(number(b, at + 13)) && number(b, at) < 256
    }

    /// Where the table starts depends on what else is saved before it.
    private static func findRecords(_ b: [UInt8]) -> [Int] {
        let known = Set(GameAction.all.flatMap(\.textIDs))
        guard b.count >= 8 + recordSize else { return [] }
        for start in 8...(b.count - recordSize) where isRecord(b, start) && known.contains(number(b, start + 13)) {
            let found = Array(sequence(first: start) { $0 + recordSize }.prefix { isRecord(b, $0) })
            if found.filter({ known.contains(number(b, $0 + 13)) }).count >= GameAction.all.count / 2 { return found }
        }
        return []
    }

    public init?(_ data: Data) {
        let b = [UInt8](data)
        guard b.count > Self.blockEnd, Self.number(b, 0) == b.count, Self.number(b, 4) == 0x8765_4321 else { return nil }
        let found = Self.findRecords(b)
        guard !found.isEmpty else { return nil }
        bytes = b
        records = found
    }

    private mutating func put(_ value: Int, at: Int) {
        for i in 0..<4 { bytes[at + i] = UInt8(truncatingIfNeeded: value >> (8 * i)) }
    }

    public var invertMouse: Bool {
        get { Self.number(bytes, Self.invertAt) == 1 }
        set { put(newValue ? 1 : 0, at: Self.invertAt) }
    }

    /// The game writes a marker before and after its settings block.
    private var hasBlock: Bool { bytes[Self.blockStart] == 0x2A && bytes[Self.blockEnd] == 0x2A }

    public var subtitles: Bool? {
        get { hasBlock ? Self.number(bytes, Self.subtitlesAt) == 1 : nil }
        set { if hasBlock, let newValue { put(newValue ? 1 : 0, at: Self.subtitlesAt) } }
    }

    public subscript(action: GameAction) -> GameKey? {
        get {
            records.first { Self.number(bytes, $0 + 13) == action.textIDs[0] }
                .map { GameKey(keyboard: bytes[$0 + 4] == 1, code: Self.number(bytes, $0 + 5)) }
        }
        set {
            guard let newValue else { return }
            for at in records where action.textIDs.contains(Self.number(bytes, at + 13)) {
                bytes[at + 4] = newValue.keyboard ? 1 : 0
                put(newValue.code, at: at + 5)
            }
        }
    }

    /// Gives an action a key. An action that had it gets this action's old key.
    public mutating func assign(_ key: GameKey, to action: GameAction) {
        if key != .none, let old = self[action] {
            for other in GameAction.all where other != action && self[other] == key { self[other] = old }
        }
        self[action] = key
    }

    public static let original: [String: GameKey] = [
        "fwd": 0x11, "back": 0x2D, "left": 0x1E, "right": 0x20, "crouch": 0x2E, "jump": 0x39, "sneak": 0x2A, "leanl": 0x10, "leanr": 0x12,
        "look": 0x21, "action": 0x1F, "inv": 0x17, "heal": 0x23, "skip": 0x0E, "reload": 0x13, "weapon": 0x2C,
    ].mapValues { GameKey(keyboard: true, code: $0) }.merging(["aim": .mouseRight, "fire": .mouseLeft]) { _, mouse in mouse }

    /// WASD, F acts, Tab opens the inventory, X holsters, V looks around. New players start with it.
    public static let modern = original.merging(
        ["back": 0x1F, "action": 0x21, "look": 0x2F, "inv": 0x0F, "weapon": 0x2D].mapValues { GameKey(keyboard: true, code: $0) }) { _, new in new }

    public mutating func apply(_ layout: [String: GameKey]) {
        for action in GameAction.all { self[action] = layout[action.id] ?? self[action] }
    }

    public func has(_ layout: [String: GameKey]) -> Bool {
        GameAction.all.allSatisfy { self[$0] == layout[$0.id] }
    }

    /// A file as the game writes it, for the demo, screenshots and tests
    public static var sample: Data {
        var b = [UInt8](repeating: 0, count: blockEnd + 1 + 8)
        b[blockStart] = 0x2A
        b[blockEnd] = 0x2A
        b[subtitlesAt] = 1
        func number(_ n: Int) -> [UInt8] { (0..<4).map { UInt8(truncatingIfNeeded: n >> (8 * $0)) } }
        for (index, entry) in GameAction.all.flatMap({ action in action.textIDs.map { ($0, modern[action.id]!) } }).enumerated() {
            b += number(index) + [entry.1.keyboard ? 1 : 0] + number(entry.1.code) + number(0) + number(entry.0)
        }
        b.replaceSubrange(0..<8, with: number(b.count) + number(0x8765_4321))
        return Data(b)
    }

    // ---- the file ----

    public static func load(_ file: URL) -> GameOptions? {
        (try? Data(contentsOf: file)).flatMap(GameOptions.init)
    }

    /// The file is read again first, because the game may have written it.
    public static func change(in file: URL, _ edit: (inout GameOptions) -> Void) throws -> GameOptions? {
        guard var options = GameOptions(try Data(contentsOf: file)) else { return nil }
        let before = options
        edit(&options)
        if options != before { try Data(options.bytes).write(to: file, options: .atomic) }
        return options
    }
}
