import GameController
import LauncherCore
import SwiftUI

struct PageView: View {
    @Environment(LauncherModel.self) private var model
    let page: Page

    var body: some View {
        if page == .mods {
            ModsPage()
        } else if page == .multiplayer {
            MultiplayerPage()
        } else {
            Form {
                switch page {
                case .display: DisplayPage()
                case .graphics: GraphicsPage()
                case .sound: SoundPage()
                case .mouseKeyboard: MouseKeyboardPage()
                case .controller: ControllerPage()
                case .game: GamePage()
                case .accessibility: AccessibilityPage()
                case .cheats: CheatsPage()
                case .mods, .multiplayer: EmptyView()
                }
                Section {} footer: {
                    Button(t("mac_defaults")) { model.restoreDefaults(page.settings) }
                        .disabled(model.isDefault(page.settings))
                        .frame(maxWidth: .infinity, alignment: .trailing)
                }
            }
            .formStyle(.grouped)
        }
    }
}

// ---- display ----

struct DisplayPage: View {
    @Environment(LauncherModel.self) private var model
    private static let rates = [30, 60, 90, 120, 144, 165, 240]

    var body: some View {
        Section {
            ResolutionRow()
            Choice(.windowed, "gfx_mode", values: [(0, t("gfx_mode_fs")), (1, t("gfx_mode_win"))])
            Choice(.frameRate, "gfx_fps", "gfx_fps_desc", values: Self.rates.map { ($0, "\($0) fps") })
            if !model.simple { Switch(.vsync, "gfx_vsync", "display_vsync_desc") }
            SliderRow(.fieldOfView, "enh_fov", "enh_fov_desc")
        }
    }
}

struct Resolution: Hashable {
    var width: Int, height: Int

    static let automatic = Resolution(width: 0, height: 0)
    var name: String { "\(width) × \(height)" }

    /// "2560x1440" or only the width, which gives 16:9
    init?(_ text: String) {
        let parts = text.split { !$0.isNumber }.compactMap { Int($0) }
        guard let w = parts.first, parts.count <= 2 else { return nil }
        let h = parts.count == 2 ? parts[1] : (w * 9 + 8) / 16
        guard (640...16384).contains(w), (480...16384).contains(h) else { return nil }
        self.init(width: w, height: h)
    }

    init(width: Int, height: Int) {
        self.width = width
        self.height = height
    }

    /// The sizes that the main screen has, in points and in pixels, the largest first.
    @MainActor static var available: [Resolution] {
        let all = [kCGDisplayShowDuplicateLowResolutionModes: true] as CFDictionary
        let modes = CGDisplayCopyAllDisplayModes(CGMainDisplayID(), all) as? [CGDisplayMode] ?? []
        let sizes = modes.flatMap { [Resolution(width: $0.width, height: $0.height), Resolution(width: $0.pixelWidth, height: $0.pixelHeight)] }
        return Set(sizes).filter { $0.width >= 800 && $0.height >= 600 }.sorted { ($0.width, $0.height) > ($1.width, $1.height) }
    }
}

struct ResolutionRow: View {
    @Environment(LauncherModel.self) private var model
    @State private var available = Resolution.available
    @State private var customizing = false
    @State private var text = ""

    private static let custom = Resolution(width: -1, height: -1)

    private var current: Resolution { Resolution(width: model.settings[.width], height: model.settings[.height]) }

    private var automatic: String {
        guard let size = NSScreen.main?.frame.size else { return t("gfx_res_auto_plain") }
        return t("gfx_res_auto", Int(size.width), Int(size.height))
    }

    private var listed: Bool { current.width == 0 || available.contains(current) }

    private var choice: Binding<Resolution> {
        Binding {
            customizing || !listed ? Self.custom : current
        } set: { new in
            customizing = new == Self.custom
            if customizing { text = listed ? "" : "\(current.width)x\(current.height)" } else { set(new) }
        }
    }

    private func set(_ size: Resolution) {
        model.change([.width: size.width, .height: size.height])
    }

    var body: some View {
        Picker(selection: choice) {
            Text(automatic).tag(Resolution.automatic)
            Divider()
            ForEach(available, id: \.self) { Text($0.name).tag($0) }
            Divider()
            Text(listed ? t("ga_intro_custom") : current.name).tag(Self.custom)
        } label: {
            RowText("gfx_res", "mac_res_desc")
        }
        if customizing || !listed {
            let size = Resolution(text)
            TextField(text: $text, prompt: Text("2560x1440")) {
                Text(t("gfx_res_custom_row"))
                Text(size.map { t("gfx_res_custom_ok", $0.width, $0.height) } ?? t(text.isEmpty ? "gfx_res_custom_off" : "gfx_res_custom_bad"))
            }
            .onAppear { if !listed { text = "\(current.width)x\(current.height)" } }
            .onChange(of: text) { if let size = Resolution(text) { set(size) } }
        }
    }
}

// ---- graphics ----

struct GraphicsPage: View {
    @Environment(LauncherModel.self) private var model

    /// Values 1 to 4 are MetalFX, 5 to 8 MTSR.
    private static let scaling = ["mac_native", "mac_quality", "mac_balanced", "mac_performance"]

    var body: some View {
        Section(t("gfx_quality")) {
            Picker(selection: model.binding(.antiAliasing)) {
                Text(t("gfx_off")).tag(0)
                scalingGroup("MetalFX", first: 1)
                scalingGroup("MTSR", first: 5)
            } label: {
                RowText("gfx_aa", "mac_aa_desc")
            }
            Choice(.textureFiltering, "gfx_af",
                   values: [(0, t("gfx_af_off")), (2, t("gfx_af_x", 4)), (3, t("gfx_af_x", 8)), (4, t("gfx_af_x", 16))])
            Choice(.xboxBrightness, "enh_brightness", "enh_brightness_desc", values: [(0, "PC"), (1, "Xbox")])
            Switch(.filmGrainOff, "gfx_grain", on: 0)
            Switch(.pillarbox, "gfx_videos", "gfx_videos_desc")
            Switch(.hdr, "mac_hdr", "mac_hdr_desc")
        }
        Section(t("gfx_effects")) {
            Choice(.xboxLighting, "enh_lighting", "enh_lighting_desc", values: [(0, "PC"), (1, "Xbox")])
            Choice(.characterLighting, "enh_characters", "enh_characters_desc", values: [(0, t("enh_characters_follow")), (1, "PC"), (2, "Xbox")])
            Choice(.characterSpecular, "enh_specular", "enh_specular_desc", values: [0, 25, 50, 75, 100].map { ($0, "\($0)%") })
                .disabled(model.settings[.characterLighting] == 1 || (model.settings[.characterLighting] == 0 && model.settings[.xboxLighting] == 0))
            Switch(.lampGlow, "enh_glow", "enh_glow_desc")
            Choice(.globalIllumination, "mac_gi", "mac_gi_desc", values: Choice.levels)
            Choice(.ambientOcclusion, "mac_ao", "mac_ao_desc", values: Choice.levels)
            Choice(.bloom, "rs_bloom", values: Choice.levels)
            Switch(.contactShadows, "mac_contact", "mac_contact_desc")
            Switch(.characterShadows, "mac_charshadows")
            Switch(.toneMapping, "mac_tone", "mac_tone_desc")
        }
    }

    private func scalingGroup(_ name: String, first: Int) -> some View {
        Section(name) {
            ForEach(Array(Self.scaling.enumerated()), id: \.offset) { index, key in
                Text("\(name) \(t(key))").tag(first + index)
            }
        }
    }
}

struct SoundPage: View {
    var body: some View {
        Section {
            Choice(.headphones, "au_output", "mac_headphones_desc", values: [(0, t("au_output_default")), (1, t("mac_headphones")), (2, t("spk_51"))])
        } footer: {
            Text(t("mac_sound_note"))
        }
    }
}

// ---- mouse and keyboard ----

struct MouseKeyboardPage: View {
    @Environment(LauncherModel.self) private var model
    @State private var changing: GameAction?

    var body: some View {
        Section {
            Switch(.modernMouse, "mo_modern", "mo_modern_desc")
            SliderRow(.sensitivity, "mo_sens", step: 10) { String(format: "%.1f", Double($0) / 100) }
                .disabled(model.settings[.modernMouse] == 0)
            Toggle(isOn: model.option(false) { $0.invertMouse } set: { $0.invertMouse = $1 }) { RowText("mo_invert") }
                .disabled(model.bindings == nil)
            if !model.simple {
                Choice(.cursorSize, "enh_cursor", "enh_cursor_desc",
                       values: [(0, t("enh_auto")), (100, "100%"), (150, "150%"), (200, "200%"), (300, "300%"), (400, "400%")])
            }
        }
        Section {
            if let bindings = model.bindings {
                ForEach(GameAction.all) { action in
                    LabeledContent(action.name) {
                        Button(bindings[action]?.title ?? t("key_none")) { changing = action }
                            .help(t("keys_edit"))
                            .accessibilityHint(t("keys_edit"))
                    }
                }
                LabeledContent(t("pad_layout")) {
                    Button(t("keys_modern")) { model.changeBindings { $0.apply(GameOptions.modern) } }
                        .disabled(bindings.has(GameOptions.modern))
                    Button(t("keys_original")) { model.changeBindings { $0.apply(GameOptions.original) } }
                        .disabled(bindings.has(GameOptions.original))
                }
            } else {
                Text(t("keys_nofile")).foregroundStyle(.secondary)
            }
        } header: {
            Text(t("keys_title"))
        }
        .sheet(item: $changing) { action in
            KeyCapture(action: action) { key in
                changing = nil
                if let key { model.changeBindings { $0.assign(key, to: action) } }
            }
        }
    }
}

// ---- controller ----

/// What the buttons of the controller can be set to: the numbers of the controller_bind_* settings, 0 is nothing.
enum PadAction {
    static let names = ["act_none", "act_action", "act_crouch", "act_reload", "act_jump", "act_heal", "act_inv", "act_sneak",
                        "act_skip", "act_weapon", "act_leanl", "act_leanr", "pad_nextweapon"]
    /// The rows of the buttons, in the order of Setting.binds
    static let titles = ["pad_a", "pad_b", "pad_x", "pad_y", "LB / L1", "RB / R1", "pad_r3", "pad_view", "pad_dup", "pad_ddown", "pad_dleft", "pad_dright"]
    static let defaults = [1, 2, 3, 4, 5, 12, 7, 6, 8, 9, 10, 11]

    static func name(_ number: Int) -> String { t(names[names.indices.contains(number) ? number : 0]) }
    static var choices: [(Int, String)] { names.indices.map { ($0, t(names[$0])) } }
    /// What each half of the touchpad can press: the numbers of controller_touchpad_left and _right.
    static var touchpad: [(Int, String)] {
        [(0, t("act_none")), (1, t("pad_view")), (2, t("pad_menu")), (3, t("pad_a")), (4, t("pad_b")), (5, t("pad_x")), (6, t("pad_y")),
         (7, "LB / L1"), (8, "RB / R1"), (9, "L3"), (10, "R3"), (11, t("pad_dup")), (12, t("pad_ddown")), (13, t("pad_dleft")), (14, t("pad_dright"))]
    }

    /// The line under the PlayStation diagram: what the touchpad does.
    static func touchpadHint(mode: Int, left: Int, right: Int) -> String {
        guard mode == 1 else { return "\(t("pad_touch")): \(t("pad_gyro_off"))" }
        func name(_ number: Int) -> String { touchpad.first { $0.0 == number }?.1 ?? t("act_none") }
        return "\(t("pad_touch_left")): \(name(left)), \(t("pad_touch_right")): \(name(right))"
    }
}

struct ControllerPage: View {
    @Environment(LauncherModel.self) private var model
    @State private var names: [String] = []
    @State private var style: PadLayoutStyle = .xbox

    /// The default is DCoTE Recomp's pad.c, and the buttons follow the settings.
    private var layout: [(String, String)] {
        func act(_ id: String) -> String { t("act_" + id) }
        func bound(_ index: Int) -> String { PadAction.name(model.settings[Setting.binds[index]]) }
        return [
            (t("pad_lstick"), t("pad_move")), (t("pad_rstick"), t("pad_lookaround")), (t("pad_r3"), bound(6)),
            ("LT / L2", act("aim")), ("RT / R2", act("fire")), ("LB / L1", bound(4)), ("RB / R1", bound(5)),
            (t("pad_a"), bound(0)), (t("pad_b"), bound(1)), (t("pad_x"), bound(2)), (t("pad_y"), bound(3)),
            (t("pad_dup"), bound(8)), (t("pad_ddown"), bound(9)), (t("pad_dleft"), bound(10)), (t("pad_dright"), bound(11)),
            (t("pad_view"), bound(7)), ("Menu / Options", t("pad_menu")),
        ]
    }

    private var status: String { names.isEmpty ? t("pad_off") : names.joined(separator: ", ") }

    var body: some View {
        ControllerRows(status: status)
        Section {
            ControllerDiagramView(style: $style)
        }
        Section {
            ForEach(layout, id: \.0) { button, what in LabeledContent(button, value: what) }
        } header: {
            Text(t("pad_layout"))
        } footer: {
            Text(t("pad_layout_hint") + " " + t("pad_menus"))
        }
        .onAppear(perform: refresh)
        .onReceive(NotificationCenter.default.publisher(for: .GCControllerDidConnect)) { _ in refresh() }
        .onReceive(NotificationCenter.default.publisher(for: .GCControllerDidDisconnect)) { _ in refresh() }
    }

    private func refresh() {
        let ctrls = GCController.controllers()
        names = ctrls.map { $0.vendorName ?? $0.productCategory }
        if ctrls.contains(where: { c in
            let low = "\(c.vendorName ?? "") \(c.productCategory)".lowercased()
            if low.contains("xbox") || low.contains("microsoft") { return false }
            return low.contains("dualshock") || low.contains("dualsense") ||
                low.contains("playstation") || low.contains("sony") ||
                (c.vendorName ?? "").lowercased().hasPrefix("wireless controller") ||
                c.productCategory.lowercased().hasPrefix("wireless controller")
        }) {
            style = .playStation
        } else if ctrls.contains(where: { c in
            let low = "\(c.vendorName ?? "") \(c.productCategory)".lowercased()
            return low.contains("nintendo") || low.contains("switch pro") ||
                low.contains("pro controller") || low.contains("joy-con") || low.contains("joycon")
        }) {
            style = .nintendo
        } else {
            style = .xbox
        }
    }
}

private struct ControllerRows: View {
    @Environment(LauncherModel.self) private var model
    let status: String

    var body: some View {
        Section {
            Toggle(isOn: model.toggle(.controller)) {
                Text(t("pad_enable"))
                Text(status)
            }
            Group {
                SliderRow(.controllerLook, "pad_look", step: 5) { "\($0)°/s" }
                Switch(.controllerInvert, "pad_invert")
                Switch(.controllerRumble, "pad_rumble", "mac_rumble_desc")
                if !model.simple {
                    SliderRow(.controllerRumbleStrength, "pad_rumble_strength", step: 5) { "\($0)%" }
                        .disabled(model.settings[.controllerRumble] == 0)
                    SliderRow(.controllerDeadzone, "pad_deadzone", step: 1) { "\($0)%" }
                    SliderRow(.controllerCurve, "pad_curve", step: 5) { String(format: "%.2f", Double($0) / 100.0) }
                    Switch(.controllerLean, "pad_lean", "pad_lean_desc")
                    Choice(.controllerGyro, "pad_gyro", "pad_gyro_desc", values: [(0, t("pad_gyro_off")), (1, t("pad_gyro_lean")), (2, t("pad_gyro_aim")), (3, t("pad_gyro_aim_lt"))])
                    SliderRow(.controllerGyroSens, "pad_gyro_sens", step: 5) { String(format: "%.2fx", Double($0) / 100.0) }
                        .disabled(model.settings[.controllerGyro] == 0)
                    Switch(.controllerGyroInvert, "pad_gyro_invert", "pad_gyro_invert_desc")
                        .disabled(model.settings[.controllerGyro] == 0)
                }
            }
            .disabled(model.settings[.controller] == 0)
        }
        if !model.simple {
            Section {
                ForEach(Array(Setting.binds.enumerated()), id: \.offset) { index, setting in
                    Choice(setting, PadAction.titles[index], values: PadAction.choices)
                }
            } header: {
                Text(t("pad_layout"))
            } footer: {
                Text(t("pad_bind_desc"))
            }
            .disabled(model.settings[.controller] == 0)
            Section {
                Switch(.controllerTouchpad, "pad_touch", "pad_touch_desc")
                Choice(.controllerTouchpadLeft, "pad_touch_left", values: PadAction.touchpad)
                    .disabled(model.settings[.controllerTouchpad] == 0)
                Choice(.controllerTouchpadRight, "pad_touch_right", values: PadAction.touchpad)
                    .disabled(model.settings[.controllerTouchpad] == 0)
            }
            .disabled(model.settings[.controller] == 0)
        }
    }
}

// ---- game ----

/// The voices: the game's own, or the Czech dub after the player has added it.
private struct VoiceRows: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        let added = CzechDub.isAvailable(model.gameFolder)
        Picker(selection: Binding { added ? model.settings[.czechVoices] : 0 } set: { model.change([.czechVoices: $0]) }) {
            Text(t("dub_original")).tag(0)
            if added { Text(verbatim: "Čeština (dabing)").tag(1) }
        } label: {
            RowText("dub_voice", "dub_note")
        }
        if !model.simple {
            HStack {
                Spacer()
                Link(t("dub_download"), destination: Product.url("czechDub"))
                Button(t("dub_zip")) { model.addCzechDub(folder: false) }
                Button(t("dub_folder")) { model.addCzechDub(folder: true) }
            }
            .disabled(model.gameFolder == nil || model.working)
        }
    }
}

struct GamePage: View {
    @Environment(LauncherModel.self) private var model
    @State private var custom = false

    private var intros: Int { model.settings[.skipIntros] }

    private var introChoice: Binding<Int> {
        Binding {
            custom || ![0, IntroVideo.recommended, IntroVideo.all].contains(intros) ? -1 : intros
        } set: { new in
            custom = new == -1
            if !custom { model.change([.skipIntros: new]) }
        }
    }

    private var introText: String {
        switch introChoice.wrappedValue {
        case 0: return "ga_intro_desc_none"
        case IntroVideo.recommended: return "ga_intro_desc_recommended"
        case IntroVideo.all: return "ga_intro_desc_all"
        default: return "ga_intro_desc_custom"
        }
    }

    var body: some View {
        Section {
            Choice(.language, "ga_lang", values: [(0, "English"), (1, "Deutsch"), (2, "Français")])
            VoiceRows()
        }
        Section(t("ga_startup_group")) {
            Picker(selection: introChoice) {
                Text(t("ga_intro_none")).tag(0)
                Text(t("ga_intro_rec")).tag(IntroVideo.recommended)
                Text(t("ga_intro_all")).tag(IntroVideo.all)
                Text(t("ga_intro_custom")).tag(-1)
            } label: {
                RowText("ga_intro", introText)
            }
            if introChoice.wrappedValue == -1 {
                ForEach(IntroVideo.allCases, id: \.self) { video in
                    Toggle(t(video.titleKey), isOn: Binding {
                        intros & video.rawValue != 0
                    } set: { on in
                        model.change([.skipIntros: on ? intros | video.rawValue : intros & ~video.rawValue])
                    })
                    .toggleStyle(.checkbox)
                }
            }
            if !model.simple { Switch(.legalSkip, "ga_legal_skip", "ga_legal_skip_desc") }
        }
        Section(t("ga_gameplay_group")) {
            Choice(.bodyFade, "ga_body_fade", "ga_body_fade_desc", values: [
                (-1, t("ga_body_original")), (60, t("ga_body_one")), (300, t("ga_body_five")), (900, t("ga_body_fifteen")), (0, t("ga_body_never"))])
            Choice(.loadingScreens, "ga_loading", "ga_loading_desc", values: [
                (0, t("ga_body_original"))] + [5, 10, 20].map { ($0, t("ga_loading_seconds", $0)) } + [(-1, t("ga_loading_button"))])
        }
        if !model.simple {
            Section(t("ga_saves_group")) {
                Switch(.saveTime24, "ga_savetime", "mac_savetime_note")
                LabeledContent(t("ga_saves")) { Button(t("mac_show")) { model.showSaves() } }
            }
        }
        Section { GameFolderRow() }
    }
}

// ---- accessibility ----

struct AccessibilityPage: View {
    @Environment(LauncherModel.self) private var model
    @State private var picking = false

    /// The colors of the Windows launcher
    private static let colors = [(-1, "acc_color_game"), (0xFFFFFF, "acc_color_white"), (0xFFE14D, "acc_color_yellow"),
                                 (0x7CFC8A, "acc_color_green"), (0x66E0FF, "acc_color_blue"), (0xFF6666, "acc_color_red")]

    private var listed: Bool { Self.colors.contains { $0.0 == model.settings[.subtitleColor] } }

    private var choice: Binding<Int> {
        Binding {
            picking || !listed ? -2 : model.settings[.subtitleColor]
        } set: { new in
            picking = new == -2
            if !picking { model.change([.subtitleColor: new]) }
        }
    }

    private var color: Binding<Color> {
        Binding {
            Color(rgb: max(model.settings[.subtitleColor], 0))
        } set: { new in
            if let rgb = NSColor(new).usingColorSpace(.sRGB) {
                let parts = [rgb.redComponent, rgb.greenComponent, rgb.blueComponent].map { Int((min(max($0, 0), 1) * 255).rounded()) }
                model.change([.subtitleColor: parts[0] << 16 | parts[1] << 8 | parts[2]])
            }
        }
    }

    var body: some View {
        Section(t("au_subtitles")) {
            SubtitlePreview().listRowInsets(EdgeInsets())
            Toggle(t("acc_show"), isOn: model.option(true) { $0.subtitles ?? true } set: { $0.subtitles = $1 })
                .disabled(model.bindings?.subtitles == nil)
                .help(model.bindings == nil ? t("keys_nofile") : "")
            Picker(selection: choice) {
                ForEach(Self.colors, id: \.0) { Text(t($0.1)).tag($0.0) }
                Text(t("ga_intro_custom")).tag(-2)
            } label: {
                RowText("acc_color", "acc_color_desc")
            }
            if choice.wrappedValue == -2 { ColorPicker(t("acc_color_pick"), selection: color, supportsOpacity: false) }
            SliderRow(.subtitleSize, "acc_size", step: 5)
            SliderRow(.subtitleBackground, "acc_back", "acc_back_desc", step: 5)
        }
        Section {
            SliderRow(.screenShake, "acc_shake", "acc_shake_desc", step: 5)
            SliderRow(.flashes, "acc_flash", "acc_flash_desc", step: 5)
            SliderRow(.viewDistortion, "acc_distort", "acc_distort_desc", step: 5)
            SliderRow(.controlDrift, "acc_drift", "acc_drift_desc", step: 5)
        } header: {
            Text(t("acc_effects"))
        } footer: {
            Text(t("acc_effects_hint") + ". " + t("acc_note"))
        }
    }
}

extension Color {
    init(rgb: Int) {
        self.init(.sRGB, red: Double(rgb >> 16 & 255) / 255, green: Double(rgb >> 8 & 255) / 255, blue: Double(rgb & 255) / 255)
    }
}

/// Subtitles roughly as the game shows them, over a dim room.
struct SubtitlePreview: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        let chosen = model.settings[.subtitleColor]
        let size = 13 * Double(model.settings[.subtitleSize]) / 100
        ZStack(alignment: .bottom) {
            LinearGradient(colors: [Color(rgb: 0x2F3A34), Color(rgb: 0x6B7A63), Color(rgb: 0x27302B)], startPoint: .topLeading, endPoint: .bottomTrailing)
            VStack(spacing: 1) {
                Text("Jack Walters").foregroundStyle(.gray)
                Text(t("acc_preview")).foregroundStyle(chosen < 0 ? .white.opacity(0.75) : Color(rgb: chosen))
            }
            .font(.system(size: size))
            .multilineTextAlignment(.center)
            .padding(.vertical, 6)
            .frame(maxWidth: .infinity)
            .background(.black.opacity(Double(model.settings[.subtitleBackground]) / 100))
            .padding(.bottom, 10)
        }
        .frame(height: 130)
        .clipped()
        .accessibilityHidden(true)
    }
}

// ---- cheats ----

struct CheatsPage: View {
    nonisolated static let groups: [(String, [(Setting, String)])] = [
        ("Play", [(.godMode, "GodMode"), (.infiniteAmmo, "InfiniteAmmo"), (.allWeapons, "GiveAllWeapons"), (.doubleEscapeTime, "DoubleEscapeTime")]),
        ("Unlocks", [(.unlockDifficulty, "UnlockDifficulty"), (.unlockCinematics, "UnlockCinematics"),
                     (.unlockBonusContent, "UnlockAllContent"), (.extendedEndMovie, "ExtendedEndMovie")]),
        ("Developer", [(.debugMenu, "DebugMenu"), (.devContinue, "DevContinue"), (.startInFlyMode, "StartInFlyMode"),
                       (.reachArm, "ReachArm"), (.pickStartMap, "PickStartMap")]),
    ]

    var body: some View {
        Section {} footer: { Text(t("cheat_restart")) }
        ForEach(Self.groups, id: \.0) { group, cheats in
            Section(t("cheat_" + group)) {
                ForEach(cheats, id: \.1) { Switch($0.0, "cheat_" + $0.1, "cheat_" + $0.1 + "_desc") }
            }
        }
    }
}
