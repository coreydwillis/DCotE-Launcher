import AppKit
import LauncherCore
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
    @AppStorage("multiplayerDifficulty") private var difficulty = 2
    @AppStorage("multiplayerFriendlyFire") private var friendlyFire = false
    @AppStorage("multiplayerCoopEnemies") private var coopEnemies = false
    @State private var checking = false
    @State private var note: String?
    @State private var problem: String?

    var body: some View {
        Form {
            Section {
                Text("Up to 4 players, on a local network or over the internet. Everyone starts in 01 House and sees the " +
                     "others walk around. Doors, deaths and selected story items are shared." +
                     " After Host, the game waits at its main menu until another player joins, then both go into 01 House together: don't choose anything in the menu.")
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                if let note {
                    Text(note).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                }
                if let last = lastStart {
                    Text(last).foregroundStyle(.orange).fixedSize(horizontal: false, vertical: true)
                }
            }
            Section {
                TextField("Player Name", text: $playerName)
                TextField("Host Address", text: $hostAddress, prompt: Text("To join: the address the host's launcher shows"))
                Picker("Difficulty", selection: $difficulty) {
                    Text("Easy").tag(1)
                    Text("Normal").tag(2)
                    Text("Hard").tag(3)
                    Text("Mythos").tag(4)
                }
                Text("When you host: everyone plays at this difficulty. Players who join get the host's.")
                    .foregroundStyle(.secondary)
                Toggle("Friendly Fire", isOn: $friendlyFire)
                Text("When you host: players' shots hurt each other. Off: shooting another player does nothing.")
                    .foregroundStyle(.secondary)
                Toggle("Twice the Enemies", isOn: $coopEnemies)
                Text("When you host: each enemy a level adds comes twice, in every player's game.")
                    .foregroundStyle(.secondary)
            }
            Section {
                LabeledContent {
                    HStack {
                        Button("Join") { join() }
                            .disabled(!model.canPlay || checking || !Self.usable(hostAddress))
                        Button("Host") {
                            if let why = HostCheck.checkPort() { problem = why; return }
                            model.play(session: Recomp.multiplayerSession(role: "host", name: playerName, address: "", difficulty: difficulty,
                                                                               friendlyFire: friendlyFire, coopEnemies: coopEnemies))
                        }
                        .buttonStyle(.borderedProminent)
                        .disabled(!model.canPlay || checking)
                    }
                } label: {
                    Text("Play Together")
                    let mine = Recomp.localAddresses()
                    Text((mine.isEmpty ? "" : "Your address: \(mine.joined(separator: ", ")). ") +
                         "Hosting uses UDP port \(Recomp.multiplayerPort): when macOS asks, allow incoming connections.")
                        .textSelection(.enabled)
                }
            }
            Section {
                Button("Teleport to Player") { catchUp() }
                    .disabled(!model.playing)
                Text("Go to where another player is, such as past a door that closed behind you. Or press F10 in the game. With more players, each use goes on to the next one.")
                    .foregroundStyle(.secondary)
            }
        }
        .formStyle(.grouped)
        .alert("Multiplayer", isPresented: Binding(get: { problem != nil }, set: { if !$0 { problem = nil } })) {
            Button("OK") { problem = nil }
        } message: {
            Text(problem ?? "")
        }
    }

    /// Checks that the host answers, then starts the game; else says why not, without starting it.
    private func join() {
        let address = hostAddress.trimmingCharacters(in: .whitespaces)
        let session = Recomp.multiplayerSession(role: "join", name: playerName, address: address)
        checking = true
        note = "Checking the host at \(address)..."
        Task {
            let result = await Task.detached { HostCheck.check(address: address) }.value
            checking = false
            if let why = result.problem {
                note = nil
                problem = why
            } else {
                note = "The host answered: \(result.answer ?? ""). Starting the game..."
                model.play(session: session)
            }
        }
    }

    private func status(in engine: URL) -> [String: String] {
        guard let text = try? String(contentsOf: engine.appending(path: "multiplayer-status.txt"), encoding: .utf8) else { return [:] }
        var values: [String: String] = [:]
        for line in text.split(whereSeparator: \.isNewline) {
            let parts = line.split(separator: "=", maxSplits: 1).map { $0.trimmingCharacters(in: .whitespaces) }
            if parts.count == 2 { values[parts[0]] = parts[1] }
        }
        return values
    }

    private func catchUp() {
        guard let engine = model.gameFolder?.appending(path: "Engine") else { return }
        let current = status(in: engine)
        guard current["state"] == "playing" else {
            problem = "Host or join a game and enter 01 House before using Teleport to Player."
            return
        }
        if let players = current["players"].flatMap({ Int($0) }), players < 2 {
            problem = "Nobody else is in the game yet."
            return
        }
        do {
            try String(Int(Date.now.timeIntervalSince1970)).write(to: engine.appending(path: "multiplayer-catchup.txt"),
                                                                 atomically: true, encoding: .utf8)
        } catch { problem = error.localizedDescription }
    }

    /// What happened at the last Host or Join, from the files the game left, or nil.
    private var lastStart: String? {
        guard !model.playing, let game = model.gameFolder else { return nil }
        let engine = game.appending(path: "Engine")
        if FileManager.default.fileExists(atPath: engine.appending(path: "multiplayer-session.txt").path) {
            return "Last start: the game did not pick up the session. Try again; if it happens again, report it with the game's log."
        }
        let values = status(in: engine)
        guard values["state"] == "failed" else { return nil }
        return "Last start failed: \(values["reason"] ?? "no reason given"). The details are in " +
            engine.appending(path: "multiplayer.log").path + "."
    }
}
