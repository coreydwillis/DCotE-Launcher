import GameController
import LauncherCore
import SwiftUI

struct PageView: View {
    @Environment(LauncherModel.self) private var model
    let page: Page

    var body: some View {
        if page == .mods {
            ModsPage()
        } else {
            Form {
                switch page {
                case .graphics: GraphicsPage()
                case .sound: SoundPage()
                case .mouseKeyboard: MouseKeyboardPage()
                case .controller: ControllerPage()
                case .accessibility: AccessibilityPage()
                case .game: GamePage()
                case .mods: EmptyView()
                }
                if !page.settings.isEmpty {
                    Section {
                        HStack {
                            Spacer()
                            Button(t("mac_defaults")) { model.restoreDefaults(page.settings) }
                                .disabled(model.isDefault(page.settings))
                        }
                    }
                }
            }
            .formStyle(.grouped)
        }
    }
}

// ---- rows ----

/// A setting with a list of values, 0 first.
struct Choice: View {
    @Environment(LauncherModel.self) private var model
    let setting: Setting
    let title: String
    let detail: String?
    let values: [String]

    init(_ setting: Setting, _ title: String, _ detail: String? = nil, values: [String]) {
        self.setting = setting
        self.title = title
        self.detail = detail
        self.values = values
    }

    static var levels: [String] { ["mac_off", "mac_low", "mac_medium", "mac_high"].map { t($0) } }

    var body: some View {
        Picker(selection: model.binding(setting)) {
            ForEach(Array(values.enumerated()), id: \.offset) { index, name in
                Text(name).tag(index)
            }
        } label: {
            Text(t(title))
            if let detail { Text(t(detail)) }
        }
    }
}

struct Switch: View {
    @Environment(LauncherModel.self) private var model
    let setting: Setting
    let title: String
    let detail: String?
    let on: Int

    /// on: the value in the settings file that shows as switched on
    init(_ setting: Setting, _ title: String, _ detail: String? = nil, on: Int = 1) {
        self.setting = setting
        self.title = title
        self.detail = detail
        self.on = on
    }

    var body: some View {
        Toggle(isOn: model.toggle(setting, on: on)) {
            Text(t(title))
            if let detail { Text(t(detail)) }
        }
    }
}

// ---- pages ----

struct GraphicsPage: View {
    @Environment(LauncherModel.self) private var model

    /// Values 1 to 4 are MetalFX, 5 to 8 MTSR.
    private static let scaling = ["mac_native", "mac_quality", "mac_balanced", "mac_performance"]

    var body: some View {
        Section(t("mac_g_image")) {
            Picker(selection: model.binding(.antiAliasing)) {
                Text(t("mac_off")).tag(0)
                scalingGroup("MetalFX", first: 1)
                scalingGroup("MTSR", first: 5)
            } label: {
                Text(t("gfx_aa"))
                Text(t("mac_aa_desc"))
            }
            Choice(.fieldOfView, "mac_fov", values: [t("mac_original"), "110%", "120%", "130%", "140%"])
            Switch(.filmGrainOff, "mac_grain", on: 0)
            Switch(.hdr, "mac_hdr", "mac_hdr_desc")
        }
        Section(t("mac_g_light")) {
            Choice(.globalIllumination, "mac_gi", "mac_gi_desc", values: Choice.levels)
            Choice(.ambientOcclusion, "mac_ao", "mac_ao_desc", values: Choice.levels)
            Choice(.bloom, "mac_bloom", values: Choice.levels)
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
        Section { Switch(.headphones, "mac_headphones", "mac_headphones_desc") }
    }
}

struct MouseKeyboardPage: View {
    var body: some View {
        Section {
            Switch(.rawMouse, "mac_rawmouse", "mac_rawmouse_desc")
        } footer: {
            Text(t("mac_mouse_note"))
        }
    }
}

struct AccessibilityPage: View {
    var body: some View {
        Section {
            Choice(.subtitleSize, "mac_subsize", values: [t("mac_original"), "125%", "150%", "175%", "200%"])
            Choice(.sanityEffects, "mac_sanity", "mac_sanity_desc", values: [t("mac_original"), "75%", "50%", "25%", t("mac_off")])
        }
    }
}

struct GamePage: View {
    var body: some View {
        Section { Switch(.skipIntro, "mac_skipintro") }
        Section { GameFolderRow() }
    }
}

struct ControllerPage: View {
    @State private var names: [String] = []

    var body: some View {
        Section {
            if names.isEmpty {
                LabeledContent {
                    EmptyView()
                } label: {
                    Text(t("mac_pad_none"))
                    Text(t("mac_pad_none_desc"))
                }
            }
            ForEach(Array(names.enumerated()), id: \.offset) { _, name in
                LabeledContent(name) { Text(t("mac_pad_connected")) }
            }
        } footer: {
            Text(t("mac_pad_note"))
        }
        .onAppear(perform: refresh)
        .onReceive(NotificationCenter.default.publisher(for: .GCControllerDidConnect)) { _ in refresh() }
        .onReceive(NotificationCenter.default.publisher(for: .GCControllerDidDisconnect)) { _ in refresh() }
    }

    private func refresh() {
        names = GCController.controllers().map { $0.vendorName ?? $0.productCategory }
    }
}

struct ModsPage: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        if model.packs.isEmpty {
            ContentUnavailableView {
                Label(t("mac_mods_none"), systemImage: Page.mods.symbol)
            } description: {
                Text(t("mac_mods_none_desc"))
            } actions: {
                Link(t("mods_studio_get"), destination: Product.url("modStudio"))
            }
        } else {
            Form {
                Section {
                    ForEach(model.packs) { pack in
                        DisclosureGroup {
                            Text(pack.details()).textSelection(.enabled)
                                .frame(maxWidth: .infinity, alignment: .leading)
                        } label: {
                            LabeledContent {
                                if pack.enabled { Text(t("tg_on")) }
                            } label: {
                                Text(pack.name)
                                Text(pack.summary())
                            }
                        }
                    }
                } footer: {
                    Text(t("mac_mods_note"))
                }
            }
            .formStyle(.grouped)
        }
    }
}
