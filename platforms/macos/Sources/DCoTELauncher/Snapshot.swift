import AppKit
import LauncherCore

/// Pictures of every page, for the docs and to check changes: --snapshot <folder>, saved as macos-<name>-<light|dark>.png.
@MainActor
enum Snapshot {
    static var openSettings: () -> Void = {}

    static func run(_ model: LauncherModel) async {
        guard let folder = model.options.snapshot else { return }
        try? await Task.sleep(for: .seconds(1.5))
        if let game = model.gameFolder {
            model.found = [FoundGame(folder: game, runner: "crossover", check: model.check)]
        }
        model.forceWelcome = true
        await save("welcome", folder)
        model.forceWelcome = false
        model.showingHome = true
        await save("home", folder)
        model.showingHome = false
        for page in Page.allCases {
            model.page = page
            await save(page.rawValue, folder)
        }
        openSettings()
        await save("settings", folder)
        front?.close()
        AboutPanel.show()
        await save("about", folder)
        NSApp.terminate(nil)
    }

    private static var front: NSWindow? { NSApp.keyWindow ?? NSApp.orderedWindows.first(where: \.isVisible) }

    private static func save(_ name: String, _ folder: String) async {
        try? await Task.sleep(for: .seconds(1.5))
        guard let window = front else { return }
        let dark = window.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
        let dir = URL(fileURLWithPath: folder)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        // the window as macOS shows it: glass isn't drawn by the window itself
        let tool = Process()
        tool.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
        tool.arguments = ["-x", "-o", "-l\(window.windowNumber)", dir.appending(path: "macos-\(name)-\(dark ? "dark" : "light").png").path]
        do {
            try tool.run()
            while tool.isRunning { try? await Task.sleep(for: .milliseconds(50)) }
        } catch {
            print("screencapture: \(error.localizedDescription)")
        }
    }
}
