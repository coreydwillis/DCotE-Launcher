import AppKit
import LauncherCore
import SwiftUI

/// Command-line options: --theme light|dark, --demo <game folder>, --snapshot <folder>.
struct Options {
    var theme: String?
    var demo: String?
    var snapshot: String?

    static let current: Options = {
        let args = CommandLine.arguments
        func value(_ name: String) -> String? {
            guard let i = args.firstIndex(of: name), i + 1 < args.count else { return nil }
            return args[i + 1]
        }
        return Options(theme: value("--theme"), demo: value("--demo"), snapshot: value("--snapshot"))
    }()
}

@main
struct DCoTELauncherApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var delegate
    @StateObject private var model = LauncherModel(options: .current)

    var body: some Scene {
        WindowGroup(t("app_title")) {
            RootView()
                .environmentObject(model)
                .frame(minWidth: 820, minHeight: 600)
        }
        .defaultSize(width: 1000, height: 760)
        .commands {
            CommandGroup(replacing: .newItem) {}
        }
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    func applicationDidFinishLaunching(_ notification: Notification) {
        if let theme = Options.current.theme {
            NSApp.appearance = NSAppearance(named: theme == "dark" ? .darkAqua : .aqua)
        }
        // also when started as a bare executable (swift run, tests)
        NSApp.setActivationPolicy(.regular)
        NSApp.activate(ignoringOtherApps: true)
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        true
    }
}
