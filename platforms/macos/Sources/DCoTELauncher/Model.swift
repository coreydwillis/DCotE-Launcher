import AppKit
import LauncherCore
import Observation
import SwiftUI
import UniformTypeIdentifiers

/// The launcher's pages, in the order of the Windows launcher.
enum Page: String, CaseIterable, Identifiable {
    case display, graphics, sound, mouseKeyboard = "mouse-keyboard", controller, game, accessibility, cheats, mods

    var id: String { rawValue }

    /// Hidden in the simple view, as on Windows
    var isExtra: Bool { [.graphics, .cheats, .mods].contains(self) }

    var titleKey: String {
        switch self {
        case .display: return "nav_display"
        case .graphics: return "nav_gfx"
        case .sound: return "nav_audio"
        case .mouseKeyboard: return "nav_mouse"
        case .controller: return "nav_pad"
        case .game: return "nav_game"
        case .accessibility: return "nav_access"
        case .cheats: return "nav_cheats"
        case .mods: return "nav_mods"
        }
    }

    var symbol: String {
        switch self {
        case .display: return "display"
        case .graphics: return "photo"
        case .sound: return "speaker.wave.2"
        case .mouseKeyboard: return "computermouse"
        case .controller: return "gamecontroller"
        case .game: return "book.closed"
        case .accessibility: return "accessibility"
        case .cheats: return "wand.and.stars"
        case .mods: return "puzzlepiece.extension"
        }
    }

    /// The settings on the page, for Restore Defaults.
    var settings: [Setting] {
        switch self {
        case .display: return [.width, .height, .windowed, .frameRate, .vsync, .fieldOfView]
        case .graphics:
            return [.antiAliasing, .textureFiltering, .xboxBrightness, .xboxLighting, .characterLighting, .characterSpecular, .lampGlow, .filmGrainOff, .pillarbox, .hdr, .globalIllumination,
                    .ambientOcclusion, .bloom, .contactShadows, .characterShadows, .toneMapping]
        case .sound: return [.headphones]
        case .mouseKeyboard: return [.modernMouse, .sensitivity, .cursorSize]
        case .controller: return [.controller, .controllerLook, .controllerInvert, .controllerRumble, .controllerLean]
        case .game: return [.language, .czechVoices, .skipIntros, .legalSkip, .bodyFade, .loadingScreens, .saveTime24]
        case .accessibility:
            return [.subtitleColor, .subtitleSize, .subtitleBackground, .screenShake, .flashes, .viewDistortion, .controlDrift]
        case .cheats: return CheatsPage.groups.flatMap { $0.1.map(\.0) }
        case .mods: return []
        }
    }
}

/// A problem to tell the player about.
struct Problem {
    let title: String
    let message: String
}

/// A mod pack to import that is there already.
struct Replacement {
    let zip: URL
    let name: String
}

/// Something that takes a while, shown in a sheet that can cancel it.
struct Work {
    let title: String
    var detail: String
    var progress = 0.0
    /// The title of the message when it doesn't work
    let failed: String
}

/// Mod packs that couldn't be applied: the player can play without them.
struct ModsError: Error {
    let text: String
}

@MainActor
@Observable
final class LauncherModel {
    static let demoDisplay = "~/Games/Call of Cthulhu - DCotE"
    private static let folderKey = "gameFolder"
    private static let languageKey = "language", updatesKey = "checkForUpdates", lastCheckKey = "lastUpdateCheck"

    let options: Options
    let demo: URL?
    /// The game's settings file. Screenshots and the demo use one of their own.
    let settingsFile: URL

    private var dataFolder: URL { settingsFile.deletingLastPathComponent() }
    private var saves: URL { dataFolder.appending(path: "Bethesda/Call of Cthulhu") }
    private var bindingsFile: URL { saves.appending(path: "Options/Configuration.Data") }

    private(set) var gameFolder: URL?
    private(set) var check = GameCheck()
    private(set) var packs: [ModPack] = []
    var changingMods = false
    /// KISS: shows only what is needed to play. Hidden settings keep their values and still apply
    var simple = Options.current.demo == nil && UserDefaults.standard.bool(forKey: "simple") {
        didSet {
            if Options.current.demo == nil { UserDefaults.standard.set(simple, forKey: "simple") }
            if simple, page?.isExtra == true { page = .display }
        }
    }
    var pages: [Page] { simple ? Page.allCases.filter { !$0.isExtra } : Page.allCases }
    var replacing: Replacement?
    var askingReplace = false
    /// What went wrong with the mods, and the answer to playing anyway
    private(set) var modErrors = ""
    var askingPlay = false
    private(set) var settings = GameSettings()
    var found: [FoundGame] = []
    private(set) var searching = false
    var showingProblem = false
    private(set) var problem: Problem?
    private(set) var work: Work?
    private var workTask: Task<Void, Never>?
    private(set) var playing = false
    var page: Page? = .display
    /// The game's own options, once the game has saved them
    private(set) var bindings: GameOptions?
    /// The language of the launcher: nil is the one of the Mac
    private(set) var language = UserDefaults.standard.string(forKey: LauncherModel.languageKey)
    private(set) var update: Updates.Release?
    var showingUpdate = false
    /// Screenshots of the first start
    var forceWelcome = false

    init(options: Options) {
        self.options = options
        demo = options.demo.map { URL(fileURLWithPath: $0).standardizedFileURL }
        let data = options.demo == nil
            ? URL.applicationSupportDirectory.appending(path: "DCoTE Recomp")
            : FileManager.default.temporaryDirectory.appending(path: "dcote-launcher-demo-\(ProcessInfo.processInfo.processIdentifier)")
        settingsFile = data.appending(path: "Enhancements.cfg")
        if let demo {
            load(demo)
        } else if let saved = UserDefaults.standard.string(forKey: Self.folderKey) {
            load(URL(fileURLWithPath: saved))
        }
        if demo != nil {
            language = options.language
            try? FileManager.default.createDirectory(at: bindingsFile.deletingLastPathComponent(), withIntermediateDirectories: true)
            try? GameOptions.sample.write(to: bindingsFile)
        }
        Language.choose(language)
        reloadSettings()
    }

    func report(_ title: String, _ message: String) {
        problem = Problem(title: title, message: message)
        showingProblem = true
    }

    // ---- the game folder ----

    /// The macOS version needs the exact GOG exe. The demo folder has a stand-in.
    func usable(_ check: GameCheck) -> Bool {
        check.ok && (check.tested || demo != nil)
    }

    var ready: Bool { gameFolder != nil && usable(check) && !forceWelcome }

    private func load(_ folder: URL) {
        gameFolder = folder
        check = GameFinder.check(folder)
        if usable(check) { ModPackReader.addBuiltIn(folder) }
        packs = ModPackReader.list(folder)
    }

    func reloadPacks() {
        packs = ModPackReader.list(gameFolder)
    }

    func start() async {
        if options.snapshot != nil {
            await Snapshot.run(self)
        } else if !ready {
            await search()
        }
        if options.snapshot == nil { await checkForUpdates(asked: false) }
    }

    func search() async {
        searching = true
        found = await Task.detached(priority: .userInitiated) { GameFinder.search("macos") }.value
        searching = false
    }

    func reason(_ check: GameCheck) -> String {
        t(check.exeFound ? "mac_bad_version" : "mac_bad_folder")
    }

    func browse() {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = true
        panel.allowedContentTypes = [UTType(filenameExtension: "exe") ?? .data]
        panel.message = t("mac_browse_title")
        if panel.runModal() == .OK, let folder = panel.url {
            choose(folder)
        }
    }

    func choose(_ chosen: URL) {
        if chosen.pathExtension.lowercased() == "exe" {
            unpack(chosen)
            return
        }
        let folder = GameFinder.gameFolder(chosen)
        let result = GameFinder.check(folder)
        guard usable(result) else {
            report(t("mac_bad_title"), reason(result))
            return
        }
        load(folder)
        if demo == nil {
            UserDefaults.standard.set(folder.path, forKey: Self.folderKey)
        }
    }

    // ---- things that take a while ----

    var working: Bool {
        get { work != nil }
        set { if !newValue { workTask?.cancel() } }
    }

    private func start(_ title: String, _ detail: String, failed: String,
                       _ action: @escaping (_ progress: @escaping @Sendable (Double) -> Void) async throws -> Void) {
        guard work == nil else { return }
        work = Work(title: title, detail: detail, failed: failed)
        workTask = Task {
            do {
                try await action { done in
                    Task { @MainActor in
                        if let now = self.work?.progress, done > now { self.work?.progress = done }
                    }
                }
                work = nil
            } catch is CancellationError {
                work = nil
            } catch let error as ModsError {
                work = nil
                modErrors = error.text
                askingPlay = true
            } catch {
                let title = work?.failed ?? failed
                work = nil
                report(title, error.localizedDescription)
            }
        }
    }

    /// GOG's offline backup installer: its files go to the player's Games folder.
    func unpack(_ installer: URL) {
        let games = demo == nil
            ? FileManager.default.homeDirectoryForCurrentUser.appending(path: "Games")
            : settingsFile.deletingLastPathComponent().appending(path: "Games")
        start(t("mac_unpacking"), t("mac_unpacking_desc"), failed: t("mac_unpack_failed")) { progress in
            self.choose(try await Installer.unpack(installer, with: Recomp.innoextract, into: games, progress: progress))
        }
    }

    /// The Czech dub that the player downloaded: its .zip, or its unpacked folder.
    func addCzechDub(folder: Bool) {
        guard let gameFolder else { return }
        let panel = NSOpenPanel()
        panel.canChooseDirectories = folder
        panel.canChooseFiles = !folder
        if !folder { panel.allowedContentTypes = [.zip] }
        panel.message = t(folder ? "dub_folder" : "dub_zip")
        guard panel.runModal() == .OK, let chosen = panel.url else { return }
        start(t("dub_working"), "", failed: t("dub_voice")) { progress in
            progress(1)   // how long it takes isn't known
            guard try await CzechDub.add(chosen, to: gameFolder) else { throw LauncherError(t("dub_invalid")) }
            self.change([.czechVoices: 1])
        }
    }

    func showGameFolder() {
        if let gameFolder {
            NSWorkspace.shared.activateFileViewerSelecting([gameFolder])
        }
    }

    /// A folder as shown: the home folder as ~, and the screenshot copy under a neutral path.
    func display(_ folder: URL?) -> String {
        guard let folder else { return "" }
        if let demo, folder.standardizedFileURL.path == demo.path {
            return Self.demoDisplay
        }
        return (folder.path as NSString).abbreviatingWithTildeInPath
    }

    // ---- settings: saved as soon as they change ----

    func reloadSettings() {
        settings = (try? GameSettings.load(settingsFile)) ?? settings
        bindings = GameOptions.load(bindingsFile)
        reloadPacks()
    }

    func change(_ changes: [Setting: Int]) {
        do {
            settings = try GameSettings.change(changes, in: settingsFile)
        } catch {
            report(t("mac_settings_failed"), error.localizedDescription)
        }
    }

    func binding(_ setting: Setting) -> Binding<Int> {
        Binding(get: { self.settings[setting] }, set: { self.change([setting: $0]) })
    }

    /// on: the value that shows as switched on
    func toggle(_ setting: Setting, on: Int = 1) -> Binding<Bool> {
        Binding(get: { self.settings[setting] == on }, set: { self.change([setting: $0 ? on : 1 - on]) })
    }

    func isDefault(_ list: [Setting]) -> Bool {
        list.allSatisfy { settings[$0] == $0.defaultValue }
    }

    func restoreDefaults(_ list: [Setting]) {
        change(Dictionary(uniqueKeysWithValues: list.map { ($0, $0.defaultValue) }))
    }

    /// Every setting, the key bindings and the game's own subtitle and mouse options
    func restoreEverything() {
        restoreDefaults(Setting.allCases)
        if bindings != nil {
            changeBindings {
                $0.apply(GameOptions.modern)
                $0.invertMouse = false
                $0.subtitles = true
            }
        }
    }

    // ---- the game's own options ----

    func changeBindings(_ edit: (inout GameOptions) -> Void) {
        do {
            bindings = try GameOptions.change(in: bindingsFile, edit)
        } catch {
            report(t("mac_settings_failed"), error.localizedDescription)
        }
    }

    /// missing: what shows before the game has saved its options
    func option(_ missing: Bool, _ get: @escaping (GameOptions) -> Bool,
                set: @escaping (inout GameOptions, Bool) -> Void) -> Binding<Bool> {
        Binding(get: { self.bindings.map(get) ?? missing }, set: { on in self.changeBindings { set(&$0, on) } })
    }

    func showSaves() {
        try? FileManager.default.createDirectory(at: saves, withIntermediateDirectories: true)
        NSWorkspace.shared.open(saves)
    }

    // ---- the launcher's own settings ----

    var languageChoice: Binding<String> {
        Binding { self.language ?? "auto" } set: { new in
            self.language = new == "auto" ? nil : new
            Language.choose(self.language)
            guard self.demo == nil else { return }
            UserDefaults.standard.set(self.language, forKey: Self.languageKey)
            // the menus of macOS itself follow after the next start
            UserDefaults.standard.set(self.language.map { [$0] }, forKey: "AppleLanguages")
        }
    }

    var checksForUpdates: Binding<Bool> {
        Binding {
            self.access(keyPath: \.update)
            return UserDefaults.standard.object(forKey: Self.updatesKey) as? Bool ?? true
        } set: { on in
            self.withMutation(keyPath: \.update) { UserDefaults.standard.set(on, forKey: Self.updatesKey) }
        }
    }

    /// At the start at most once a day, and only a newer version is worth a message.
    func checkForUpdates(asked: Bool) async {
        let defaults = UserDefaults.standard
        if !asked {
            guard demo == nil, checksForUpdates.wrappedValue,
                  Date.now.timeIntervalSince1970 - defaults.double(forKey: Self.lastCheckKey) > 86_400 else { return }
        }
        do {
            let release = try await Updates.newest()
            if demo == nil { defaults.set(Date.now.timeIntervalSince1970, forKey: Self.lastCheckKey) }
            if Updates.isNewer(release.version, than: Product.value("version")) {
                update = release
                showingUpdate = true
            } else if asked {
                report(t("info_updates"), t("upd_current", Product.value("version")))
            }
        } catch {
            if asked { report(t("info_updates"), t("upd_failed")) }
        }
    }

    // ---- playing ----

    /// Builds without DCoTE Recomp show the settings only.
    var canPlay: Bool { Recomp.included && ready && work == nil && !playing && !changingMods }

    func startMultiplayer(role: String, address: String, code: String) {
        guard canPlay, ModTool.included, let game = gameFolder else { return }
        let logs = dataFolder.appending(path: "multiplayer")
        do {
            try Recomp.startMultiplayer(game, role: role, address: address, code: code, data: logs) { status in
                self.playing = false
                if status != 0 { self.report("Multiplayer closed", "See movement.log in the latest folder under \(logs.path).") }
            }
            playing = true
        } catch {
            report("Multiplayer could not start", error.localizedDescription)
        }
    }

    func play() {
        guard canPlay, let game = gameFolder else { return }
        // also without a pack that is on: the files of packs that were turned off go away
        let applied = FileManager.default.fileExists(atPath: game.appending(path: "mods/.modpacks.txt").path)
        guard ModTool.included, applied || packs.contains(where: \.enabled) else { return run(game) }
        start(t("st_mods"), "", failed: t("mac_mods_failed")) { progress in
            progress(1)   // how long it takes isn't known
            let errors = try await ModTool.run(game, ["apply"]) { line in
                Task { @MainActor in self.work?.detail = line }
            }
            try Task.checkCancellation()
            guard errors.isEmpty else { throw ModsError(text: errors.joined(separator: "\n")) }
            self.work = Work(title: t("mac_preparing"), detail: t("mac_preparing_desc"), failed: t("mac_prepare_title"))
            try await self.launch(game, progress)
        }
    }

    func playAnyway() {
        if let gameFolder { run(gameFolder) }
    }

    private func run(_ game: URL) {
        start(t("mac_preparing"), t("mac_preparing_desc"), failed: t("mac_prepare_title")) { progress in
            try await self.launch(game, progress)
        }
    }

    private func launch(_ game: URL, _ progress: @escaping @Sendable (Double) -> Void) async throws {
        // the launcher was quit and opened again while the game runs
        if Recomp.showRunning() { return }
        try await Recomp.prepare(game, progress: progress)
        try Task.checkCancellation()
        try Recomp.start(game) {
            self.playing = false
            self.reloadSettings()
        }
        playing = true
    }
}
