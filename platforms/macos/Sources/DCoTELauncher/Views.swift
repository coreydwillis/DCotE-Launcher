import AppKit
import LauncherCore
import SwiftUI

// ---- frame ---------------------------------------------------------------------------------------------

struct RootView: View {
    @EnvironmentObject var model: LauncherModel

    var body: some View {
        Group {
            if model.showSetup || model.gameFolder == nil {
                SetupView()
            } else {
                MainView()
            }
        }
        .onAppear { model.start() }
    }
}

/// The header: an accent gradient with the game's name, as on Windows. No game artwork.
struct HeroView: View {
    var subtitle: String

    var body: some View {
        ZStack(alignment: .leading) {
            LinearGradient(colors: [Color.accentColor.opacity(0.55), Color(white: 0.06)],
                           startPoint: .leading, endPoint: .trailing)
                .background(Color(white: 0.06))
            VStack(alignment: .leading, spacing: 2) {
                Text(t("hero_kicker")).font(.caption).foregroundColor(.white.opacity(0.8))
                Text(t("hero_title")).font(.system(size: 28, weight: .semibold)).foregroundColor(.white)
                Text(subtitle).font(.callout).foregroundColor(.white.opacity(0.8))
            }
            .padding(.horizontal, 24)
        }
        .frame(height: 104)
        .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
    }
}

/// Says what the preview can do, with a link to the roadmap.
struct PreviewBanner: View {
    var body: some View {
        HStack(spacing: 10) {
            Image(systemName: "hammer")
            Text(t("preview_short", LauncherModel.platform)).lineLimit(2)
            Spacer()
            Link(t("preview_roadmap"), destination: Product.url("roadmap"))
        }
        .font(.callout)
        .padding(10)
        .background(RoundedRectangle(cornerRadius: 8).fill(Color.accentColor.opacity(0.12)))
    }
}

// ---- setup ---------------------------------------------------------------------------------------------

struct SetupView: View {
    @EnvironmentObject var model: LauncherModel

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            HeroView(subtitle: t("su_hero_plain", Product.value("version")))
            Text(t("setup_title")).font(.title2.weight(.semibold))
            Text(t("setup_desc_macos")).foregroundColor(.secondary).fixedSize(horizontal: false, vertical: true)
            Form {
                Section {
                    if model.searching {
                        HStack { ProgressView().controlSize(.small); Text(t("setup_searching")) }
                    } else if model.found.isEmpty {
                        Label(t("setup_none"), systemImage: "questionmark.folder")
                    }
                    ForEach(model.found) { game in
                        FoundRow(game: game)
                    }
                }
            }
            .formStyle(.grouped)
            Text(t("setup_later")).font(.callout).foregroundColor(.secondary).fixedSize(horizontal: false, vertical: true)
            HStack {
                Button(t("setup_search")) { model.search() }.disabled(model.searching)
                Button(t("setup_browse")) { model.browse() }
                Spacer()
                if model.gameFolder != nil {
                    Button(t("btn_close")) { model.showSetup = false }
                }
            }
        }
        .padding(20)
    }
}

struct FoundRow: View {
    @EnvironmentObject var model: LauncherModel
    let game: FoundGame

    var body: some View {
        HStack(alignment: .top, spacing: 12) {
            Image(systemName: game.check.ok ? "checkmark.circle.fill" : "exclamationmark.triangle.fill")
                .foregroundColor(game.check.ok ? .green : .orange)
            VStack(alignment: .leading, spacing: 2) {
                Text(model.display(game.folder)).font(.body)
                Text(t("setup_found_in", t("runner_" + game.runner))).font(.caption).foregroundColor(.secondary)
                if game.check.ok {
                    Text((game.check.tested ? t("su_ok_tested") : t("su_ok_untested")) + "  " + game.check.version)
                        .font(.caption).foregroundColor(.secondary)
                } else {
                    Text(t("setup_bad") + " " + game.check.problems.joined(separator: " "))
                        .font(.caption).foregroundColor(.orange)
                }
            }
            Spacer()
            Button(t("setup_use")) { model.use(game.folder) }
                .disabled(!game.check.ok)
                .buttonStyle(.borderedProminent)
        }
        .padding(.vertical, 4)
    }
}

// ---- main window ---------------------------------------------------------------------------------------

struct MainView: View {
    @EnvironmentObject var model: LauncherModel

    var body: some View {
        NavigationSplitView {
            List(Page.allCases, selection: $model.page) { page in
                Label(t(page.titleKey), systemImage: page.symbol).tag(page)
            }
            .navigationSplitViewColumnWidth(min: 190, ideal: 210)
            .safeAreaInset(edge: .bottom) {
                Text(t("motto")).font(.caption).foregroundColor(.secondary)
                    .frame(maxWidth: .infinity, alignment: .leading).padding(14)
            }
        } detail: {
            VStack(spacing: 12) {
                HeroView(subtitle: t("hero_launcher", Product.value("version")))
                PreviewBanner()
                PageView(page: model.page ?? .graphics)
            }
            .padding(16)
            .navigationTitle(t(model.page?.titleKey ?? "nav_gfx"))
        }
        .toolbar {
            ToolbarItemGroup(placement: .primaryAction) {
                Button { } label: { Label(t("btn_apply"), systemImage: "square.and.arrow.down") }
                    .disabled(true).help(t("later_tip"))
                Button { } label: { Label(t("btn_play"), systemImage: "play.fill") }
                    .disabled(true).help(t("later_tip"))
            }
        }
    }
}

struct PageView: View {
    @EnvironmentObject var model: LauncherModel
    let page: Page

    var body: some View {
        switch page {
        case .graphics: GraphicsPage()
        case .sound: SoundPage()
        case .mouseKeyboard: MouseKeyboardPage()
        case .controller: ControllerPage()
        case .game: GamePage()
        case .mods: ModsPage()
        case .about: AboutPage()
        }
    }
}

// ---- pages: the settings show how they will look; changing them comes later ------------------------------

/// A settings page: a grouped form whose first section says the settings can't be changed yet.
struct PreviewForm<Content: View>: View {
    @ViewBuilder var content: Content

    var body: some View {
        Form {
            Section {
                content.disabled(true)
            } footer: {
                Text(t("page_note_preview"))
            }
        }
        .formStyle(.grouped)
    }
}

struct GraphicsPage: View {
    var body: some View {
        PreviewForm {
            Picker(selection: .constant(0)) { Text(t("gfx_res_auto_plain")).tag(0) } label: { Label(t("gfx_res"), systemImage: "arrow.up.left.and.arrow.down.right") }
            Toggle(isOn: .constant(false)) { Label(t("gfx_res_custom_row"), systemImage: "pencil") }
            Picker(selection: .constant(0)) {
                Text(t("gfx_mode_fs")).tag(0); Text(t("gfx_mode_bl")).tag(1); Text(t("gfx_mode_win")).tag(2)
            } label: { Label(t("gfx_mode"), systemImage: "display") }
            Picker(selection: .constant(3)) {
                Text(t("gfx_off")).tag(0); Text("2x MSAA").tag(1); Text("4x MSAA").tag(2); Text("8x MSAA").tag(3)
            } label: { Label(t("gfx_aa"), systemImage: "paintpalette") }
            Picker(selection: .constant(16)) {
                Text(t("gfx_af_off")).tag(0)
                ForEach([2, 4, 8, 16], id: \.self) { n in Text(t("gfx_af_x", n)).tag(n) }
            } label: { Label(t("gfx_af"), systemImage: "line.3.horizontal.decrease") }
            Toggle(isOn: .constant(true)) { Label(t("gfx_vsync"), systemImage: "arrow.triangle.2.circlepath") }
            Toggle(isOn: .constant(true)) { Label(t("gfx_stretch"), systemImage: "photo") }
            Toggle(isOn: .constant(true)) { Label(t("gfx_grain"), systemImage: "film") }
        }
    }
}

struct SoundPage: View {
    var body: some View {
        Form {
            Section {
                Toggle(isOn: .constant(true)) { Label(t("au_subtitles"), systemImage: "captions.bubble") }.disabled(true)
            } footer: { Text(t("page_note_preview")) }
            Section { Text(t("au_note")).foregroundColor(.secondary) }
        }
        .formStyle(.grouped)
    }
}

struct MouseKeyboardPage: View {
    var body: some View {
        Form {
            Section {
                Toggle(isOn: .constant(true)) {
                    Label { VStack(alignment: .leading) { Text(t("mo_modern")); Text(t("mo_modern_desc")).font(.caption).foregroundColor(.secondary) } }
                        icon: { Image(systemName: "computermouse") }
                }
                LabeledContent(t("mo_sens")) { Text("2.0") }
                Toggle(t("mo_invert"), isOn: .constant(false))
            } footer: { Text(t("page_note_preview")) }
            .disabled(true)
            Section(t("keys_title")) {
                HStack {
                    Label(t("keys_title"), systemImage: "keyboard")
                    Spacer()
                    Button(t("keys_original")) {}.disabled(true)
                    Button(t("keys_modern")) {}.disabled(true)
                }
                .help(t("later_tip"))
            }
        }
        .formStyle(.grouped)
    }
}

struct ControllerPage: View {
    var body: some View {
        PreviewForm {
            Toggle(isOn: .constant(true)) { Label(t("pad_enable"), systemImage: "gamecontroller") }
            LabeledContent(t("pad_look")) { Slider(value: .constant(180), in: 60...360).frame(width: 200) }
            Toggle(t("pad_invert"), isOn: .constant(false))
        }
    }
}

struct GamePage: View {
    @EnvironmentObject var model: LauncherModel

    var body: some View {
        PreviewForm {
            Picker(selection: .constant(0)) { Text("English").tag(0); Text("Deutsch").tag(1) } label: { Label(t("ga_lang"), systemImage: "globe") }
            Picker(selection: .constant(1)) {
                Text(t("ga_intro_none")).tag(0); Text(t("ga_intro_rec")).tag(1); Text(t("ga_intro_all")).tag(2); Text(t("ga_intro_custom")).tag(3)
            } label: { described(t("ga_intro"), t("ga_intro_desc_recommended"), "forward.end") }
            Toggle(isOn: .constant(true)) { described(t("ga_savetime"), t("ga_savetime_note"), "clock") }
            Toggle(isOn: .constant(model.check.largeAddressAware)) { described(t("ga_laa"), t("ga_laa_desc"), "memorychip") }
            LabeledContent { Button(t("ga_saves_open")) {} } label: { Label(t("ga_saves"), systemImage: "folder") }
        }
    }

    func described(_ title: String, _ detail: String, _ symbol: String) -> some View {
        Label {
            VStack(alignment: .leading) { Text(title); Text(detail).font(.caption).foregroundColor(.secondary) }
        } icon: { Image(systemName: symbol) }
    }
}

struct ModsPage: View {
    @EnvironmentObject var model: LauncherModel

    var body: some View {
        Form {
            Section {
                if model.packs.isEmpty {
                    Text(t("mods_none_preview")).foregroundColor(.secondary)
                }
                ForEach(model.packs) { pack in
                    DisclosureGroup {
                        Text(pack.details()).font(.callout).textSelection(.enabled)
                            .frame(maxWidth: .infinity, alignment: .leading).padding(.vertical, 4)
                    } label: {
                        HStack(alignment: .top) {
                            Image(systemName: pack.enabled ? "checkmark.square.fill" : "square")
                                .foregroundColor(pack.enabled ? .accentColor : .secondary)
                            VStack(alignment: .leading, spacing: 2) {
                                Text(pack.name + (pack.version.isEmpty ? "" : "  " + pack.version))
                                Text(pack.summary()).font(.caption).foregroundColor(.secondary)
                            }
                        }
                    }
                }
            } footer: { Text(t("mods_note_preview")) }
            Section {
                LabeledContent {
                    Link(t("mods_studio_get"), destination: Product.url("modStudio"))
                } label: {
                    Label {
                        VStack(alignment: .leading) { Text(t("mods_studio")); Text(t("mods_studio_desc")).font(.caption).foregroundColor(.secondary) }
                    } icon: { Image(systemName: "hammer") }
                }
            }
        }
        .formStyle(.grouped)
    }
}

struct AboutPage: View {
    @EnvironmentObject var model: LauncherModel

    var gameText: String {
        guard model.gameFolder != nil else { return t("game_none") }
        let c = model.check
        let state = c.tested ? t("info_tested") : c.ok ? t("info_untested") : c.problems.joined(separator: " | ")
        return model.display(model.gameFolder) + "\n" + c.version + (c.largeAddressAware ? "  ·  Large Address Aware" : "") + "\n" + state
    }

    var body: some View {
        Form {
            Section {
                LabeledContent {
                    Link(t("info_site"), destination: Product.url("repo"))
                } label: {
                    Label { VStack(alignment: .leading) { Text(Product.value("name")); Text(t("info_version", Product.value("version"))).font(.caption).foregroundColor(.secondary) } }
                        icon: { Image(systemName: "info.circle") }
                }
                LabeledContent {
                    Link(t("preview_roadmap"), destination: Product.url("roadmap"))
                } label: {
                    Label { VStack(alignment: .leading) { Text(t("info_platform")); Text(t("preview_body", LauncherModel.platform)).font(.caption).foregroundColor(.secondary) } }
                        icon: { Image(systemName: "laptopcomputer") }
                }
                LabeledContent {
                    HStack {
                        Button(t("game_open")) { model.openGameFolder() }.disabled(model.gameFolder == nil)
                        Button(t("setup_change")) { model.changeGame() }
                    }
                } label: {
                    Label { VStack(alignment: .leading) { Text(t("info_gamecard")); Text(gameText).font(.caption).foregroundColor(.secondary) } }
                        icon: { Image(systemName: "gamecontroller") }
                }
            }
            Section {
                Link(t("info_link_original"), destination: Product.url("original"))
                Link(t("info_studio"), destination: Product.url("modStudio"))
                Link("Widescreen Fixes Pack", destination: URL(string: "https://github.com/ThirteenAG/WidescreenFixesPack")!)
                Link(t("info_link_license"), destination: Product.url("license"))
            } header: { Text(t("info_credits")) } footer: { Text(t("info_components")) }
        }
        .formStyle(.grouped)
    }
}
