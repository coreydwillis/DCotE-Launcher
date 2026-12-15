import AppKit
import SwiftUI

/// The Multiplayer (Preview) page: Host or Join start the game as Play does, with a session file that takes it
/// straight to 01 House (docs/multiplayer.md). The same page, with the same fields, is in the Windows and Linux
/// launchers.
struct MultiplayerPage: View {
    /// a host address to join: a name or an IP address, with nothing the session file can't hold
    static func usable(_ address: String) -> Bool {
        let target = address.trimmingCharacters(in: .whitespaces)
        return !target.isEmpty && !target.contains { $0.isWhitespace || $0 == "=" }
    }

    @Environment(LauncherModel.self) private var model
    @AppStorage("multiplayerName") private var playerName = NSFullUserName()
    @AppStorage("multiplayerAddress") private var hostAddress = ""

    var body: some View {
        Form {
            Section {
                Text("Up to 4 players, on a local network or over the internet. Everyone starts in 01 House and sees the " +
                     "others walk around. The story, enemies and doors are not shared yet." +
                     " After Host or Join, the game shows its main menu for a moment and then goes into 01 House by itself: don't choose anything there.")
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                if let last = lastStart {
                    Text(last).foregroundStyle(.orange).fixedSize(horizontal: false, vertical: true)
                }
            }
            Section {
                TextField("Player Name", text: $playerName)
                TextField("Host Address", text: $hostAddress, prompt: Text("To join: the address the host's launcher shows"))
            }
            Section {
                LabeledContent {
                    HStack {
                        Button("Join") {
                            model.play(session: Recomp.multiplayerSession(role: "join", name: playerName,
                                                                          address: hostAddress.trimmingCharacters(in: .whitespaces)))
                        }
                        .disabled(!model.canPlay || !Self.usable(hostAddress))
                        Button("Host") {
                            model.play(session: Recomp.multiplayerSession(role: "host", name: playerName, address: ""))
                        }
                        .buttonStyle(.borderedProminent)
                        .disabled(!model.canPlay)
                    }
                } label: {
                    Text("Play Together")
                    let mine = Recomp.localAddresses()
                    Text((mine.isEmpty ? "" : "Your address: \(mine.joined(separator: ", ")). ") +
                         "Hosting uses UDP port \(Recomp.multiplayerPort): when macOS asks, allow incoming connections.")
                        .textSelection(.enabled)
                }
            }
        }
        .formStyle(.grouped)
    }

    /// What happened at the last Host or Join, from the files the game left, or nil.
    private var lastStart: String? {
        guard !model.playing, let game = model.gameFolder else { return nil }
        let engine = game.appending(path: "Engine")
        if FileManager.default.fileExists(atPath: engine.appending(path: "multiplayer-session.txt").path) {
            return "Last start: the game did not pick up the session. Try again; if it happens again, report it with the game's log."
        }
        guard let text = try? String(contentsOf: engine.appending(path: "multiplayer-status.txt"), encoding: .utf8) else { return nil }
        var values: [String: String] = [:]
        for line in text.split(whereSeparator: \.isNewline) {
            let parts = line.split(separator: "=", maxSplits: 1).map { $0.trimmingCharacters(in: .whitespaces) }
            if parts.count == 2 { values[parts[0]] = parts[1] }
        }
        guard values["state"] == "failed" else { return nil }
        return "Last start failed: \(values["reason"] ?? "no reason given")."
    }
}
