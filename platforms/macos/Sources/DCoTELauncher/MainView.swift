import LauncherCore
import SwiftUI

struct RootView: View {
    @Environment(LauncherModel.self) private var model
    @Environment(\.openSettings) private var openSettings
    @State private var controller = ControllerMonitor()

    var body: some View {
        @Bindable var model = model
        Group {
            if model.ready {
                if model.showingHome {
                    HomeView(controller: controller)
                } else {
                    MainView(controller: controller)
                }
            } else {
                WelcomeView()
            }
        }
        .task {
            Snapshot.openSettings = { openSettings() }
            controller.attach(model: model)
            await model.start()
        }
        .onDisappear { controller.detach() }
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
            if model.canInstall(release) {
                Button(t("mac_upd_install")) { model.installUpdate(release) }
                    .keyboardShortcut(.defaultAction)
            }
            Link(t("upd_open"), destination: release.page)
            Button(t("btn_cancel"), role: .cancel) {}
        } message: { release in
            Text(model.updateMessage(release))
        }
    }
}

struct HomeView: View {
    @Environment(LauncherModel.self) private var model
    let controller: ControllerMonitor
    @AppStorage("multiplayerServer") private var server = PsyNet.defaultServer

    private func open(_ target: Page) {
        model.page = target
        model.showingHome = false
    }

    var body: some View {
        VStack(spacing: 0) {
            VStack(alignment: .leading, spacing: 4) {
                Text("CALL OF CTHULHU")
                    .font(.caption.weight(.semibold))
                    .foregroundStyle(.secondary)
                Text("Dark Corners of the Earth")
                    .font(.largeTitle.bold())
                Text(t("home_version", Product.value("version")))
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 28)
            .padding(.vertical, 20)
            .background(.regularMaterial)

            ScrollView {
                VStack(spacing: 12) {
                    Button { model.play() } label: {
                        HStack(spacing: 12) {
                            Image(systemName: "play.fill").font(.title2)
                            VStack(alignment: .leading, spacing: 2) {
                                Text(model.playing ? t("home_running") : t("btn_play"))
                                    .font(.title2.bold())
                                Text(model.playing ? t("home_running_sub") : t("home_play_sub"))
                                    .font(.callout)
                                    .opacity(0.88)
                            }
                        }
                        .foregroundStyle(.white)
                        .frame(maxWidth: .infinity, minHeight: 72)
                        .background(
                            Color.accentColor.opacity(model.canPlay ? 1 : 0.45),
                            in: RoundedRectangle(cornerRadius: 10, style: .continuous)
                        )
                        .contentShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
                    }
                    .buttonStyle(.plain)
                    .disabled(!model.canPlay)

                    homeRow(
                        icon: "globe",
                        title: t("home_join"),
                        subtitle: t("home_join_sub"),
                        badge: model.onlinePlayers.map(PsyNet.onlinePlayersLabel) ?? t("home_join_badge")
                    ) {
                        model.multiplayerTab = "join"
                        open(.multiplayer)
                    }
                    homeRow(icon: "person.2.fill", title: t("home_host"), subtitle: t("home_host_sub")) {
                        model.multiplayerTab = "host"
                        open(.multiplayer)
                    }
                    homeRow(icon: "gearshape.fill", title: t("home_settings"), subtitle: t("home_settings_sub")) {
                        open(.display)
                    }
                    homeRow(icon: "puzzlepiece.extension.fill", title: t("nav_mods"), subtitle: t("home_mods_sub")) {
                        open(.mods)
                    }

                    HStack(spacing: 12) {
                        Circle()
                            .fill((model.playing || model.canPlay) ? Color.green : Color.orange)
                            .frame(width: 10, height: 10)
                        VStack(alignment: .leading, spacing: 2) {
                            Text(model.playing ? t("home_running") : (model.canPlay ? t("home_ready") : t("home_setup_required")))
                                .font(.headline)
                            Text(model.display(model.gameFolder))
                                .font(.caption)
                                .foregroundStyle(.secondary)
                                .lineLimit(1)
                                .truncationMode(.middle)
                        }
                        Spacer()
                        Button(t("mac_check_updates")) {
                            Task { await model.checkForUpdates(asked: true) }
                        }
                    }
                    .padding(16)
                    .background(RoundedRectangle(cornerRadius: 12).fill(.quaternary.opacity(0.5)))
                    .padding(.top, 8)
                }
                .frame(maxWidth: 640)
                .padding(.horizontal, 28)
                .padding(.vertical, 28)
                .frame(maxWidth: .infinity)
            }
        }
        .safeAreaInset(edge: .bottom) {
            if let name = controller.connectedName {
                HStack(spacing: 8) {
                    Image(systemName: "gamecontroller.fill")
                        .foregroundStyle(Color.accentColor)
                    Text("Controller detected: \(name)")
                        .font(.callout)
                    Spacer()
                    Text(controller.buttonHint)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                .padding(.horizontal, 16)
                .padding(.vertical, 8)
                .background(.regularMaterial)
            }
        }
        .task {
            guard model.demo == nil, model.options.snapshot == nil else { return }
            while !Task.isCancelled {
                if model.showingHome && !model.playing && NSApp.isActive {
                    let target = server.trimmingCharacters(in: .whitespaces)
                    let host = target.isEmpty ? PsyNet.defaultServer : target
                    let count = await Task.detached { PsyNet.onlinePlayerCount(server: host) }.value
                    model.onlinePlayers = count
                    let waitSeconds: UInt64 = count == 0 ? 10 : 30
                    try? await Task.sleep(for: .seconds(waitSeconds))
                } else {
                    try? await Task.sleep(for: .seconds(5))
                }
            }
        }
    }

    private func homeRow(icon: String, title: String, subtitle: String, badge: String? = nil, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 14) {
                Image(systemName: icon)
                    .font(.title3)
                    .frame(width: 28)
                    .foregroundStyle(Color.accentColor)
                VStack(alignment: .leading, spacing: 2) {
                    Text(title).font(.headline)
                    Text(subtitle).font(.caption).foregroundStyle(.secondary)
                }
                Spacer()
                if let badge {
                    Text(badge)
                        .font(.caption)
                        .padding(.horizontal, 10)
                        .padding(.vertical, 4)
                        .background(Capsule().strokeBorder(.secondary.opacity(0.4)))
                } else {
                    Image(systemName: "chevron.right")
                        .font(.caption.weight(.semibold))
                        .foregroundStyle(.secondary)
                }
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 14)
            .background(RoundedRectangle(cornerRadius: 12).fill(.quaternary.opacity(0.5)))
            .contentShape(RoundedRectangle(cornerRadius: 12))
        }
        .buttonStyle(.plain)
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
    @Environment(LauncherModel.self) private var model
    let controller: ControllerMonitor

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
                    ToolbarItem(placement: .navigation) {
                        Button { model.showingHome = true } label: {
                            Label(t("home_title"), systemImage: "chevron.left")
                                .labelStyle(.titleAndIcon)
                        }
                        .help(t("home_back"))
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
                .safeAreaInset(edge: .bottom) {
                    if let name = controller.connectedName {
                        HStack(spacing: 8) {
                            Image(systemName: "gamecontroller.fill")
                                .foregroundStyle(Color.accentColor)
                            Text("Controller detected: \(name)")
                                .font(.callout)
                            Spacer()
                            Text(controller.buttonHint)
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                        .padding(.horizontal, 16)
                        .padding(.vertical, 8)
                        .background(.regularMaterial)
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
            Picker(t("info_lang"), selection: model.languageChoice) {
                Text(t("mac_lang_auto")).tag("auto")
                Divider()
                ForEach(Language.all, id: \.code) { Text($0.name).tag($0.code) }
            }
            Toggle(isOn: model.checksForUpdates) {
                Text(t("info_updates"))
                Text(t("mac_updates_desc"))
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
