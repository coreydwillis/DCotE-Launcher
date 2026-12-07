import AppKit
import LauncherCore
import SwiftUI

/// The launcher's pages, in the same order as on Windows.
enum Page: String, CaseIterable, Identifiable {
    case graphics, sound, mouseKeyboard = "mouse-keyboard", controller, game, mods, about

    var id: String { rawValue }

    var titleKey: String {
        switch self {
        case .graphics: return "nav_gfx"
        case .sound: return "nav_audio"
        case .mouseKeyboard: return "nav_mouse"
        case .controller: return "nav_pad"
        case .game: return "nav_game"
        case .mods: return "nav_mods"
        case .about: return "nav_info"
        }
    }

    var symbol: String {
        switch self {
        case .graphics: return "display"
        case .sound: return "speaker.wave.2"
        case .mouseKeyboard: return "keyboard"
        case .controller: return "gamecontroller"
        case .game: return "gearshape"
        case .mods: return "puzzlepiece.extension"
        case .about: return "info.circle"
        }
    }
}

final class LauncherModel: ObservableObject {
    static let platform = "macOS"
    static let demoDisplay = "~/Games/Call of Cthulhu - DCotE"
    private static let folderKey = "gameFolder"

    let options: Options
    let demo: URL?

    @Published var gameFolder: URL?
    @Published var check = GameCheck()
    @Published var packs: [ModPack] = []
    @Published var found: [FoundGame] = []
    @Published var searching = false
    @Published var showSetup = false
    @Published var page: Page? = .graphics

    init(options: Options) {
        self.options = options
        demo = options.demo.map { URL(fileURLWithPath: $0).standardizedFileURL }
        if let demo = demo {
            load(demo)
        } else if let saved = UserDefaults.standard.string(forKey: Self.folderKey) {
            load(URL(fileURLWithPath: saved))
        }
    }

    private func load(_ folder: URL) {
        gameFolder = folder
        check = GameFinder.check(folder)
        packs = ModPackReader.list(folder)
    }

    /// Called when the window shows.
    func start() {
        if options.snapshot != nil {
            runSnapshots()
        } else if gameFolder == nil {
            search()
        }
    }

    func search() {
        searching = true
        found = []
        DispatchQueue.global(qos: .userInitiated).async {
            let results = GameFinder.search("macos")
            DispatchQueue.main.async {
                self.found = results
                self.searching = false
            }
        }
    }

    func browse() {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.allowsMultipleSelection = false
        panel.message = t("setup_browse_title")
        panel.prompt = t("setup_browse")
        if panel.runModal() == .OK, let url = panel.url {
            found = [FoundGame(folder: url, runner: "manual", check: GameFinder.check(url))]
        }
    }

    func use(_ folder: URL) {
        load(folder)
        if demo == nil {
            UserDefaults.standard.set(folder.path, forKey: Self.folderKey)
        }
        showSetup = false
    }

    func changeGame() {
        showSetup = true
        search()
    }

    func openGameFolder() {
        if let folder = gameFolder {
            NSWorkspace.shared.open(folder)
        }
    }

    /// A folder as shown: the home folder as ~, and the screenshot copy under a neutral path.
    func display(_ folder: URL?) -> String {
        guard let folder = folder else { return "" }
        if let demo = demo, folder.standardizedFileURL.path == demo.path {
            return Self.demoDisplay
        }
        let home = FileManager.default.homeDirectoryForCurrentUser.path
        return folder.path.hasPrefix(home + "/") ? "~" + folder.path.dropFirst(home.count) : folder.path
    }

    // ---- screenshots (--snapshot) -----------------------------------------------------------------------

    private func runSnapshots() {
        guard let folder = options.snapshot else { return }
        var steps: [(String, () -> Void)] = [("setup", {
            self.showSetup = true
            if let game = self.gameFolder {
                self.found = [FoundGame(folder: game, runner: "crossover", check: self.check)]
            }
        })]
        for page in Page.allCases {
            steps.append((page.rawValue, {
                self.showSetup = false
                self.page = page
            }))
        }
        let all = steps

        func step(_ index: Int) {
            guard index < all.count else {
                NSApp.terminate(nil)
                return
            }
            all[index].1()
            DispatchQueue.main.asyncAfter(deadline: .now() + 1.2) {
                Snapshot.save(name: all[index].0, folder: folder)
                step(index + 1)
            }
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { step(0) }
    }
}

enum Snapshot {
    /// Saves the window's contents as macos-<name>-<light|dark>.png.
    static func save(name: String, folder: String) {
        guard let window = NSApp.windows.first(where: { $0.isVisible && $0.contentView != nil }),
              let content = window.contentView else { return }
        let view = content.superview ?? content          // the frame view: title bar and toolbar too
        guard let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { return }
        view.cacheDisplay(in: view.bounds, to: rep)
        let dark = window.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
        let dir = URL(fileURLWithPath: folder)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        if let png = rep.representation(using: .png, properties: [:]) {
            try? png.write(to: dir.appendingPathComponent("macos-\(name)-\(dark ? "dark" : "light").png"))
        }
    }
}
