import LauncherCore
import SwiftUI

struct RootView: View {
    @Environment(LauncherModel.self) private var model
    @Environment(\.openSettings) private var openSettings

    var body: some View {
        @Bindable var model = model
        Group {
            if model.ready {
                MainView()
            } else {
                WelcomeView()
            }
        }
        .task {
            Snapshot.openSettings = { openSettings() }
            await model.start()
        }
        .sheet(isPresented: $model.working) { WorkView() }
        // the game's menus write the same file
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            model.reloadSettings()
        }
        .alert(model.problem?.title ?? "", isPresented: $model.showingProblem, presenting: model.problem) { _ in
        } message: { problem in
            Text(problem.message)
        }
    }
}

struct WorkView: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(model.work?.title ?? "").font(.headline)
            ProgressView(value: model.work?.progress ?? 1)
            Text(model.work?.detail ?? "").foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            Button(t("mac_cancel"), role: .cancel) { model.working = false }
                .keyboardShortcut(.cancelAction)
                .frame(maxWidth: .infinity, alignment: .trailing)
        }
        .padding(20)
        .frame(width: 400)
        .interactiveDismissDisabled()
    }
}

struct MainView: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        @Bindable var model = model
        NavigationSplitView {
            List(Page.allCases, selection: $model.page) { page in
                Label(t(page.titleKey), systemImage: page.symbol).tag(page)
            }
            .navigationSplitViewColumnWidth(min: 190, ideal: 210)
        } detail: {
            PageView(page: model.page ?? .graphics)
                .navigationTitle(t((model.page ?? .graphics).titleKey))
                .toolbar {
                    ToolbarItem(placement: .primaryAction) {
                        Button { model.play() } label: {
                            Label(t("btn_play"), systemImage: "play.fill").labelStyle(.titleAndIcon)
                        }
                        .buttonStyle(.glassProminent)
                        .disabled(!model.canPlay)
                        .help(Recomp.included ? t("btn_play") : t("mac_play_later"))
                    }
                }
        }
    }
}

/// The first start, or when the game folder is gone.
struct WelcomeView: View {
    @Environment(LauncherModel.self) private var model
    @State private var dropping = false

    var body: some View {
        VStack(spacing: 20) {
            VStack(spacing: 8) {
                Image(nsImage: NSApp.applicationIconImage)
                    .resizable().frame(width: 96, height: 96)
                    .accessibilityHidden(true)
                Text(t("mac_welcome")).font(.largeTitle.bold())
                Text(t("mac_welcome_desc"))
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: 460)
                Link(t("mac_get_game"), destination: Product.url("getGame"))
            }
            .padding(.top, 28)

            if model.searching {
                ProgressView(t("mac_searching")).controlSize(.small)
            } else if !model.found.isEmpty {
                Form {
                    Section(t("mac_found")) {
                        ForEach(model.found) { FoundRow(game: $0) }
                    }
                }
                .formStyle(.grouped)
                .scrollBounceBehavior(.basedOnSize)
                .frame(maxWidth: 560)
            }

            Spacer(minLength: 0)
            HStack {
                Button(t("mac_search")) { Task { await model.search() } }
                    .buttonStyle(.glass)
                    .disabled(model.searching)
                Button(t("mac_choose_any")) { model.browse() }
                    .buttonStyle(.glassProminent)
                    .keyboardShortcut(.defaultAction)
            }
            .controlSize(.large)
            .padding(.bottom, 24)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color.accentColor.opacity(dropping ? 0.12 : 0))
        .dropDestination(for: URL.self) { urls, _ in
            guard let folder = urls.first else { return false }
            model.choose(folder)
            return true
        } isTargeted: { dropping = $0 }
    }
}

struct FoundRow: View {
    @Environment(LauncherModel.self) private var model
    let game: FoundGame

    var body: some View {
        let usable = model.usable(game.check)
        LabeledContent {
            Button(t("mac_use")) { model.choose(game.folder) }.disabled(!usable)
        } label: {
            Text(model.display(game.folder))
            Text(usable ? t("setup_found_in", t("runner_" + game.runner)) : model.reason(game.check))
        }
    }
}

/// The Settings window (Command-comma): what belongs to the launcher, not the game.
struct LauncherSettings: View {
    @Environment(LauncherModel.self) private var model
    @State private var asking = false

    var body: some View {
        Form {
            GameFolderRow()
            LabeledContent(t("mac_all_settings")) {
                Button(t("mac_all_defaults")) { asking = true }
                    .disabled(model.isDefault(Setting.allCases))
            }
        }
        .formStyle(.grouped)
        .confirmationDialog(t("mac_all_defaults_ask"), isPresented: $asking) {
            Button(t("mac_defaults"), role: .destructive) { model.restoreDefaults(Setting.allCases) }
        }
        .frame(width: 560)
        .fixedSize(horizontal: false, vertical: true)
    }
}

struct GameFolderRow: View {
    @Environment(LauncherModel.self) private var model

    var body: some View {
        LabeledContent {
            Button(t("mac_show")) { model.showGameFolder() }.disabled(model.gameFolder == nil)
            Button(t("mac_choose")) { model.browse() }
        } label: {
            Text(t("mac_folder"))
            Text(model.gameFolder == nil ? t("game_none") : model.display(model.gameFolder))
        }
    }
}
