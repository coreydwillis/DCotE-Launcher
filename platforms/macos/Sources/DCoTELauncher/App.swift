import AppKit
import LauncherCore
import SwiftUI

/// Command-line options: --theme light|dark, --demo <game folder>, --snapshot <folder>,
/// --language <code>.
struct Options: Sendable {
    var theme: String?
    var demo: String?
    var snapshot: String?
    var language: String?

    static let current: Options = {
        let args = CommandLine.arguments
        func value(_ name: String) -> String? {
            guard let i = args.firstIndex(of: name), i + 1 < args.count else { return nil }
            return args[i + 1]
        }
        return Options(theme: value("--theme"), demo: value("--demo"), snapshot: value("--snapshot"), language: value("--language"))
    }()
}

@main
struct DCoTELauncherApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var delegate
    @State private var model = LauncherModel(options: .current)

    var body: some Scene {
        // one window: closing it quits the app
        Window(t("app_title"), id: "main") {
            RootView()
                .environment(model)
                .frame(minWidth: 720, minHeight: 480)
        }
        .defaultSize(width: 920, height: 660)
        .commands { LauncherCommands(model: model) }

        Settings {
            LauncherSettings().environment(model)
        }
    }
}

struct LauncherCommands: Commands {
    let model: LauncherModel

    var body: some Commands {
        let _ = model.language
        CommandGroup(replacing: .appInfo) {
            Button(t("mac_about")) { AboutPanel.show() }
            Button(t("mac_check_updates")) { Task { await model.checkForUpdates(asked: true) } }
        }
        CommandGroup(replacing: .newItem) {
            Button(t("mac_choose")) { model.browse() }
                .keyboardShortcut("o")
            Button(t("mac_show")) { model.showGameFolder() }
                .disabled(model.gameFolder == nil)
        }
        CommandGroup(before: .sidebar) {
            ForEach(Array(Page.allCases.enumerated()), id: \.element) { index, page in
                Button(t(page.titleKey)) { model.page = page }
                    .keyboardShortcut(KeyEquivalent(Character("\(index + 1)")))
            }
            .disabled(!model.ready)
            Divider()
        }
        CommandMenu(t("nav_game")) {
            Button(t("btn_play")) { model.play() }
                .keyboardShortcut("r")
                .disabled(!model.canPlay)
        }
        CommandGroup(replacing: .help) {
            Link(t("mac_guide"), destination: Product.url("guide"))
            Link(t("mac_report"), destination: Product.url("issues"))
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
        NSApp.activate()
    }
}

/// The standard About panel, with the credits as links.
enum AboutPanel {
    private static let recomp = "https://github.com/Alyx-ML/Call-of-Cthulhu-Dark-Corners-of-the-Earth-MacOS-Metal"
    private static let credits: [(name: String, url: String, what: String)] = [
        ("Corey Willis", "https://github.com/coreydwillis", "Launcher and Mod Studio"),
        ("BockwurstWilly", "https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch", "Original HD Patch"),
        ("Alyx-ML", recomp, "The game on Apple silicon"),
        ("NightSightProductions", recomp + "/tree/main/Recomp-Framework", "Recomp-Framework"),
        ("cerwym", "https://github.com/cerwym/CoCFix", "CoCFix"),
        ("sucklead", "https://github.com/sucklead/DCoTETools", "DCoTETools"),
    ]

    @MainActor
    static func show() {
        let style = NSMutableParagraphStyle()
        style.alignment = .center
        style.paragraphSpacing = 2
        let base: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: NSFont.smallSystemFontSize),
            .foregroundColor: NSColor.labelColor,
            .paragraphStyle: style,
        ]
        let text = NSMutableAttributedString()
        for credit in credits {
            var link = base
            link[.link] = URL(string: credit.url)
            text.append(NSAttributedString(string: credit.name, attributes: link))
            text.append(NSAttributedString(string: "  \(credit.what)\n", attributes: base))
        }
        if Recomp.included {
            text.append(NSAttributedString(string: "DCoTE Recomp \(Recomp.version)", attributes: base))
        }
        NSApp.orderFrontStandardAboutPanel(options: [.credits: text])
        NSApp.activate()
    }
}
