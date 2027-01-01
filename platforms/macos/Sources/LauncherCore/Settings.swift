import Foundation

/// The settings of the macOS version of the game, named as in its settings file: coc_enh_keys in enhance.c and
/// coc_cfg_keys in settings.c of DCoTE Recomp. Keep the ranges and defaults the same there.
public enum Setting: String, CaseIterable, Sendable {
    // display
    case width = "resolution_width", height = "resolution_height"
    case windowed, vsync
    case frameRate = "frame_rate"
    case fieldOfView = "field_of_view_percent"
    // graphics
    case antiAliasing = "anti_aliasing"
    case textureFiltering = "anisotropic_filtering"
    case globalIllumination = "global_illumination"
    case ambientOcclusion = "ambient_occlusion"
    case contactShadows = "contact_shadows"
    case characterShadows = "sharp_character_shadows"
    case bloom
    case toneMapping = "tone_mapping"
    case hdr
    case xboxBrightness = "xbox_brightness"
    case xboxLighting = "xbox_lighting"
    /// 0 follows xboxLighting, 1 is PC, 2 is Xbox
    case characterLighting = "character_lighting"
    case characterSpecular = "character_specular"
    case lampGlow = "lamp_glow"
    /// 0 is the game's film grain, 1 turns it off
    case filmGrainOff = "film_grain"
    case pillarbox = "pillarbox_videos"
    // sound
    case headphones = "headphone_audio"
    // mouse and controller
    case modernMouse = "modern_mouse"
    case sensitivity = "mouse_sensitivity"
    case cursorSize = "cursor_size"
    case controller
    case controllerLook = "controller_look_speed"
    case controllerDeadzone = "controller_deadzone_percent"
    case controllerCurve = "controller_curve_percent"
    case controllerInvert = "controller_invert"
    case controllerRumble = "controller_rumble"
    case controllerRumbleStrength = "controller_rumble_strength_percent"
    case controllerLean = "controller_analog_lean"
    case controllerGyro = "controller_gyro_mode"
    case controllerGyroSens = "controller_gyro_sensitivity_percent"
    case controllerGyroInvert = "controller_gyro_invert"
    case controllerBindA = "controller_bind_a"
    case controllerBindB = "controller_bind_b"
    case controllerBindX = "controller_bind_x"
    case controllerBindY = "controller_bind_y"
    case controllerBindLB = "controller_bind_lb"
    case controllerBindRB = "controller_bind_rb"
    case controllerBindR3 = "controller_bind_r3"
    case controllerBindBack = "controller_bind_back"
    case controllerBindDPadUp = "controller_bind_dpad_up"
    case controllerBindDPadDown = "controller_bind_dpad_down"
    case controllerBindDPadLeft = "controller_bind_dpad_left"
    case controllerBindDPadRight = "controller_bind_dpad_right"
    case controllerTouchpad = "controller_touchpad_mode"
    case controllerTouchpadLeft = "controller_touchpad_left"
    case controllerTouchpadRight = "controller_touchpad_right"
    // accessibility
    case subtitleColor = "subtitle_color"
    case subtitleSize = "subtitle_size_percent"
    case subtitleBackground = "subtitle_background"
    case screenShake = "screen_shake"
    case flashes
    case viewDistortion = "view_distortion"
    case controlDrift = "control_drift"
    // game
    case language
    case czechVoices = "czech_voices"
    case saveTime24 = "save_time_24h"
    case legalSkip = "skip_legal_video"
    /// Bits: see IntroVideo
    case skipIntros = "skip_intro_videos"
    case bodyFade = "body_fade_seconds"
    case loadingScreens = "loading_screen_time"
    // cheats
    case godMode = "cheat_god_mode"
    case infiniteAmmo = "cheat_infinite_ammo"
    case allWeapons = "cheat_all_weapons"
    case doubleEscapeTime = "cheat_double_escape_time"
    case unlockDifficulty = "cheat_unlock_difficulty"
    case unlockCinematics = "cheat_unlock_cinematics"
    case unlockBonusContent = "cheat_unlock_bonus_content"
    case extendedEndMovie = "cheat_extended_end_movie"
    case debugMenu = "cheat_debug_menu"
    case devContinue = "cheat_dev_continue"
    case startInFlyMode = "cheat_start_in_fly_mode"
    case reachArm = "cheat_reach_arm"
    case pickStartMap = "cheat_pick_start_map"

    public var range: ClosedRange<Int> {
        switch self {
        case .width, .height: return 0...16384
        case .frameRate: return 30...240
        case .fieldOfView: return 50...160
        case .antiAliasing: return 0...8
        case .textureFiltering: return 0...4
        case .globalIllumination, .ambientOcclusion, .bloom: return 0...3
        case .sensitivity: return 10...1000
        case .cursorSize: return 0...800
        case .controllerLook: return 60...400
        case .controllerDeadzone: return 5...60
        case .controllerCurve: return 100...300
        case .controllerRumbleStrength: return 0...200
        case .controllerGyro: return 0...3
        case .controllerBindA, .controllerBindB, .controllerBindX, .controllerBindY, .controllerBindLB, .controllerBindRB, .controllerBindR3, .controllerBindBack, .controllerBindDPadUp, .controllerBindDPadDown, .controllerBindDPadLeft, .controllerBindDPadRight: return 0...12
        case .controllerTouchpadLeft, .controllerTouchpadRight: return 0...14
        case .controllerGyroSens: return 25...400
        case .subtitleColor: return -1...0xFFFFFF
        case .subtitleSize: return 50...200
        case .subtitleBackground, .screenShake, .flashes, .viewDistortion, .controlDrift, .characterSpecular: return 0...100
        case .language, .characterLighting, .headphones: return 0...2
        case .skipIntros: return 0...IntroVideo.all
        case .bodyFade: return -1...900
        case .loadingScreens: return -1...20
        default: return 0...1
        }
    }

    /// The buttons of the controller that can be set to an action, as controller_bind_* in settings.json: A, B, X, Y, LB, RB, R3,
    /// View or Share, and the D-pad up, down, left and right.
    public static let binds: [Setting] = [.controllerBindA, .controllerBindB, .controllerBindX, .controllerBindY, .controllerBindLB, .controllerBindRB, .controllerBindR3, .controllerBindBack, .controllerBindDPadUp, .controllerBindDPadDown, .controllerBindDPadLeft, .controllerBindDPadRight]

    public var defaultValue: Int {
        switch self {
        case .vsync, .pillarbox, .modernMouse, .controller, .controllerRumble, .saveTime24, .legalSkip, .lampGlow: return 1
        case .controllerDeadzone: return 15
        case .controllerBindA: return 1
        case .controllerBindB: return 2
        case .controllerBindX: return 3
        case .controllerBindY: return 4
        case .controllerBindLB: return 5
        case .controllerBindRB: return 12
        case .controllerBindR3: return 7
        case .controllerBindBack: return 6
        case .controllerBindDPadUp: return 8
        case .controllerBindDPadDown: return 9
        case .controllerBindDPadLeft: return 10
        case .controllerBindDPadRight: return 11
        case .controllerTouchpadLeft: return 1
        case .controllerTouchpadRight: return 2
        case .frameRate: return 60
        case .fieldOfView, .controllerCurve, .controllerRumbleStrength, .controllerGyroSens, .subtitleSize, .screenShake, .flashes, .viewDistortion, .controlDrift, .characterSpecular: return 100
        case .textureFiltering: return 4
        case .sensitivity, .controllerLook: return 200
        case .subtitleColor: return -1
        case .subtitleBackground: return 80
        case .skipIntros: return IntroVideo.recommended
        case .bodyFade: return 300
        case .loadingScreens: return 10
        default: return 0
        }
    }

    /// The settings that the file had before version 1.6.0-2 have the names of enhance.c's menu steps.
    fileprivate static let before: Set<Setting> = [
        .antiAliasing, .textureFiltering, .globalIllumination, .ambientOcclusion, .contactShadows, .characterShadows, .bloom,
        .toneMapping, .hdr, .filmGrainOff, .headphones,
    ]
}

/// The videos at the start of the game. The raw values are the bits of skip_intro_videos, as in Windows' CoCHD.ini names.
public enum IntroVideo: Int, CaseIterable, Sendable {
    case legal = 1, bethesda = 2, headfirst = 4, warning = 8, callOfCthulhu = 16

    public static let all = 31
    public static let recommended = legal.rawValue | bethesda.rawValue

    public var titleKey: String {
        switch self {
        case .legal: return "intro_legal"
        case .bethesda: return "intro_beth_logo"
        case .headfirst: return "intro_hf_logo"
        case .warning: return "intro_warning"
        case .callOfCthulhu: return "intro_cocdcote_logo"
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
        var old: [String: Int] = [:]
        for line in text.split(whereSeparator: \.isNewline) {
            guard let (key, value) = Self.parse(line), let number = Int(value) else { continue }
            if let setting = Setting(rawValue: key) {
                if setting.range.contains(number) { values[setting] = number }
            } else {
                old[key] = number
            }
        }
        // a file from before 1.6.0-2: its steps, where the player changed them
        guard values.keys.allSatisfy({ Setting.before.contains($0) }) else { return }
        if let step = old["field_of_view"], (1...4).contains(step) { values[.fieldOfView] = 100 + 10 * step }
        if let step = old["subtitle_size"], (1...4).contains(step) { values[.subtitleSize] = 100 + 25 * step }
        if let step = old["sanity_effects"], (1...4).contains(step) { values[.viewDistortion] = 100 - 25 * step }
        if old["skip_intro"] == 1 { values[.skipIntros] = IntroVideo.all }
    }

    public subscript(setting: Setting) -> Int {
        get { values[setting] ?? setting.defaultValue }
        set { values[setting] = min(max(newValue, setting.range.lowerBound), setting.range.upperBound) }
    }

    public static func == (a: GameSettings, b: GameSettings) -> Bool {
        Setting.allCases.allSatisfy { a[$0] == b[$0] }
    }

    private static func parse(_ line: Substring) -> (String, String)? {
        let line = line.trimmingCharacters(in: .whitespaces)
        guard !line.hasPrefix("#"), let equals = line.firstIndex(of: "=") else { return nil }
        return (String(line[..<equals]), String(line[line.index(after: equals)...]))
    }

    /// The file's text with some settings changed. Every other line stays, such as the HDR calibration.
    static func text(_ old: String, changing settings: [Setting: Int]) -> String {
        let current = GameSettings(text: old)
        // values that came from an older file are written with their new names
        var left = current.values.filter { !Setting.before.contains($0.key) }
        left.merge(settings) { _, new in new }
        var written = Set<Setting>()
        var lines = old.split(whereSeparator: \.isNewline).compactMap { line -> String? in
            guard let (key, _) = parse(line), let setting = Setting(rawValue: key) else { return String(line) }
            // a key that is there twice is written once
            guard !written.contains(setting) else { return nil }
            written.insert(setting)
            return left.removeValue(forKey: setting).map { "\(key)=\($0)" } ?? String(line)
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
