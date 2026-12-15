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
        .id(model.language)   // every text again in the new language
        .sheet(isPresented: $model.working) { WorkView() }
        // the game's menus write the same file
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            model.reloadSettings()
        }
        .alert(model.problem?.title ?? "", isPresented: $model.showingProblem, presenting: model.problem) { _ in
        } message: { problem in
            Text(problem.message)
        }
        .alert(t("mac_mods_failed"), isPresented: $model.askingPlay) {
            Button(t("btn_play")) { model.playAnyway() }
            Button(t("btn_cancel"), role: .cancel) {}
        } message: {
            Text(t("mac_mods_anyway", model.modErrors))
        }
        .alert(t("info_updates"), isPresented: $model.showingUpdate, presenting: model.update) { release in
            Link(t("upd_open"), destination: release.page)
            Button(t("btn_cancel"), role: .cancel) {}
        } message: { release in
            Text(t("upd_available", release.version, Product.value("version")))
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
            Button(t("btn_cancel"), role: .cancel) { model.working = false }
                .keyboardShortcut(.cancelAction)
                .frame(maxWidth: .infinity, alignment: .trailing)
        }
        .padding(20)
        .frame(width: 400)
        .interactiveDismissDisabled()
    }
}

struct MainView: View {
    /// a host address to join: a name or an IP address, with nothing the session file can't hold
    static func usable(_ address: String) -> Bool {
        let target = address.trimmingCharacters(in: .whitespaces)
        return !target.isEmpty && !target.contains { $0.isWhitespace || $0 == "=" }
    }

    @Environment(LauncherModel.self) private var model
    @State private var multiplayer = false
    @AppStorage("multiplayerName") private var playerName = NSFullUserName()
    @AppStorage("multiplayerAddress") private var hostAddress = ""

    var body: some View {
        @Bindable var model = model
        NavigationSplitView {
            List(model.pages, selection: $model.page) { page in
                Label(t(page.titleKey), systemImage: page.symbol).tag(page)
            }
            .navigationSplitViewColumnWidth(min: 190, ideal: 210)
        } detail: {
            PageView(page: model.page ?? .display)
                .navigationTitle(t((model.page ?? .display).titleKey))
                .toolbar {
                    if model.demo == nil {
                        ToolbarItem(placement: .automatic) {
                            Button("Multiplayer", systemImage: "person.2") {
                                multiplayer = true
                            }
                            .disabled(!model.canPlay)
                        }
                    }
                    ToolbarItem(placement: .automatic) {
                        // a toolbar leaves out the toggle's own label, and draws its border right around the switch
                        HStack(spacing: 8) {
                            Text("KISS").font(.callout.weight(.semibold)).fixedSize().accessibilityHidden(true)
                            Toggle("KISS", isOn: $model.simple)
                                .labelsHidden()
                                .toggleStyle(.switch)
                                .controlSize(.small)
                        }
                        .padding(.horizontal, 12)
                        .padding(.vertical, 6)
                        .contentShape(.rect)
                        .help("Keep It Simple Stupid")
                    }
                    ToolbarItem(placement: .primaryAction) {
                        Button { model.play() } label: {
                            Label(t("btn_play"), systemImage: "play.fill").labelStyle(.titleAndIcon)
                        }
                        .buttonStyle(.glassProminent)
                        .disabled(!model.canPlay)
                        .help(Recomp.included ? t("btn_play") : t("mac_play_later"))
                    }
                }
                .sheet(isPresented: $multiplayer) {
                    VStack(alignment: .leading, spacing: 14) {
                        Text("Multiplayer Preview").font(.headline)
                        Text("Up to 4 players, on a local network or over the internet. The game starts in 01 House. " +
                             "Hosting uses UDP port \(Recomp.multiplayerPort): when macOS asks, allow incoming connections.")
                            .foregroundStyle(.secondary)
                            .fixedSize(horizontal: false, vertical: true)
                        let mine = Recomp.localAddresses()
                        if !mine.isEmpty {
                            Text("Your address: \(mine.joined(separator: ", "))").textSelection(.enabled)
                        }
                        TextField("Player name", text: $playerName)
                        TextField("Host address (to join)", text: $hostAddress)
                        HStack {
                            Button(t("btn_cancel"), role: .cancel) { multiplayer = false }
                            Spacer()
                            Button("Join") {
                                multiplayer = false
                                model.play(session: Recomp.multiplayerSession(role: "join", name: playerName,
                                                                              address: hostAddress.trimmingCharacters(in: .whitespaces)))
                            }
                            .disabled(!Self.usable(hostAddress))
                            Button("Host") {
                                multiplayer = false
                                model.play(session: Recomp.multiplayerSession(role: "host", name: playerName, address: ""))
                            }
                            .keyboardShortcut(.defaultAction)
                        }
                    }.padding(20).frame(width: 380)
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
            Picker(t("info_lang"), selection: model.languageChoice) {
                Text(t("mac_lang_auto")).tag("auto")
                Divider()
                ForEach(Language.all, id: \.code) { Text($0.name).tag($0.code) }
            }
            Toggle(isOn: model.checksForUpdates) {
                Text(t("info_updates"))
                Text(t("info_updates_desc"))
            }
            LabeledContent(t("info_version", Product.value("version"))) {
                Button(t("info_check_now")) { Task { await model.checkForUpdates(asked: true) } }
            }
            LabeledContent {
                Button(t("reset_button") + "…", role: .destructive) { asking = true }
            } label: {
                Text(t("reset_all"))
                Text(t("reset_desc"))
            }
        }
        .formStyle(.grouped)
        .confirmationDialog(t("mac_all_defaults_ask"), isPresented: $asking) {
            Button(t("reset_button"), role: .destructive) { model.restoreEverything() }
            Button(t("btn_cancel"), role: .cancel) {}
        }
        .id(model.language)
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
