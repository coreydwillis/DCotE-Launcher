import AppKit
import LauncherCore
import Observation
import SwiftUI
import UniformTypeIdentifiers

/// The launcher's pages.
enum Page: String, CaseIterable, Identifiable {
    case graphics, sound, mouseKeyboard = "mouse-keyboard", controller, accessibility, game, mods

    var id: String { rawValue }

    var titleKey: String {
        switch self {
        case .graphics: return "nav_gfx"
        case .sound: return "nav_audio"
        case .mouseKeyboard: return "nav_mouse"
        case .controller: return "nav_pad"
        case .accessibility: return "mac_access"
        case .game: return "nav_game"
        case .mods: return "nav_mods"
        }
    }

    var symbol: String {
        switch self {
        case .graphics: return "display"
        case .sound: return "speaker.wave.2"
        case .mouseKeyboard: return "computermouse"
        case .controller: return "gamecontroller"
        case .accessibility: return "accessibility"
        case .game: return "book.closed"
        case .mods: return "puzzlepiece.extension"
        }
    }

    /// The settings on the page, for Restore Defaults.
    var settings: [Setting] {
        switch self {
        case .graphics:
            return [.antiAliasing, .fieldOfView, .filmGrainOff, .hdr, .globalIllumination, .ambientOcclusion, .contactShadows,
                    .characterShadows, .bloom, .toneMapping]
        case .sound: return [.headphones]
        case .mouseKeyboard: return [.rawMouse]
        case .accessibility: return [.subtitleSize, .sanityEffects]
        case .game: return [.skipIntro]
        case .controller, .mods: return []
        }
    }
}

/// A problem to tell the player about.
struct Problem {
    let title: String
    let message: String
}

/// Something that takes a while, shown in a sheet that can cancel it.
struct Work {
    let title: String
    let detail: String
    var progress = 0.0
}

@MainActor
@Observable
final class LauncherModel {
    static let demoDisplay = "~/Games/Call of Cthulhu - DCotE"
    private static let folderKey = "gameFolder"

    let options: Options
    let demo: URL?
    /// The game's settings file. Screenshots and the demo use one of their own.
    let settingsFile: URL

    private(set) var gameFolder: URL?
    private(set) var check = GameCheck()
    private(set) var packs: [ModPack] = []
    private(set) var settings = GameSettings()
    var found: [FoundGame] = []
    private(set) var searching = false
    var showingProblem = false
    private(set) var problem: Problem?
    private(set) var work: Work?
    private var workTask: Task<Void, Never>?
    private(set) var playing = false
    var page: Page? = .graphics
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
        reloadSettings()
    }

    private func report(_ title: String, _ message: String) {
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
        packs = ModPackReader.list(folder)
    }

    func start() async {
        if options.snapshot != nil {
            await Snapshot.run(self)
        } else if !ready {
            await search()
        }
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
        work = Work(title: title, detail: detail)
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
            } catch {
                work = nil
                report(failed, error.localizedDescription)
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
        list.allSatisfy { settings[$0] == 0 }
    }

    func restoreDefaults(_ list: [Setting]) {
        change(Dictionary(uniqueKeysWithValues: list.map { ($0, 0) }))
    }

    // ---- playing ----

    /// Builds without DCoTE Recomp show the settings only.
    var canPlay: Bool { Recomp.included && ready && work == nil && !playing }

    func play() {
        guard canPlay, let game = gameFolder else { return }
        start(t("mac_preparing"), t("mac_preparing_desc"), failed: t("mac_prepare_title")) { progress in
            try await Recomp.prepare(game, progress: progress)
            try Task.checkCancellation()
            try Recomp.start(game) {
                self.playing = false
                self.reloadSettings()
            }
            self.playing = true
        }
    }
}
