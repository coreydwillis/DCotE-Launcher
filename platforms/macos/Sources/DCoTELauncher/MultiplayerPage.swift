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
    @AppStorage("multiplayerName") private var playerName = "Player"   // not the account's name: a listed room shows it to everyone
    @AppStorage("multiplayerAddress") private var hostAddress = ""
    @AppStorage("multiplayerMode") private var mode = "coop"
    @AppStorage("multiplayerMap") private var mapLevel = "01_HOUSE"
    @AppStorage("multiplayerDifficulty") private var difficulty = 2
    @AppStorage("multiplayerAllowMods") private var allowMods = false
    @AppStorage("multiplayerFriendlyFire") private var friendlyFire = false
    @AppStorage("multiplayerCoopEnemies") private var coopEnemies = false
    @AppStorage("multiplayerOnline") private var online = true
    @AppStorage("multiplayerListed") private var listed = true
    @AppStorage("multiplayerRoomName") private var roomName = ""
    @AppStorage("multiplayerServer") private var server = PsyNet.defaultServer
    @AppStorage("multiplayerRoomServer") private var roomServer = ""   // the last room's: an invite can name another one
    @State private var publicRooms: [PsyNet.Room] = []
    @State private var publicNote: String? = "Checking PsyNet server (\(PsyNet.defaultServer))..."
    @State private var publicServer = PsyNet.defaultServer   // the server the list came from
    @State private var publicMisses = 0                      // questions in a row with no answer
    @State private var listing = false
    @FocusState private var editingServer: Bool
    @State private var checking = false
    @State private var note: String?
    @State private var problem: String?

    var body: some View {
        Form {
            Section {
                Text("Up to 8 players across Windows, macOS and Linux. Host chooses the mode, map and whether mod packs are allowed." +
                     " After Host, the game waits at its main menu until another player joins, then everyone starts together: don't choose anything in the menu.")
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
            }
            Section {
                if let publicNote {
                    Text(publicNote).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
                }
                ForEach(publicRooms) { room in
                    LabeledContent {
                        Button("Join") {
                            hostAddress = PsyNet.invite(room: room.code, server: publicServer)
                            join()
                        }
                        .disabled(!model.canPlay || checking || !room.joinable)
                    } label: {
                        Text(room.summary)
                    }
                }
                Button("Refresh") { Task { await listPublic(asked: true) } }
                    .disabled(listing)
            } header: {
                Text("Public Games")
            } footer: {
                Text("Rooms that hosts listed on the PsyNet server. Joining one needs no address. The list updates by itself.")
            }
            Section {
                TextField("Host Address or Room Code", text: $hostAddress,
                          prompt: Text("To join: an address, a room code, or an invite (CODE@server)"))
                Picker("Mode", selection: $mode) {
                    ForEach(HostCheck.modes, id: \.id) { entry in
                        Text(entry.name).tag(entry.id)
                    }
                }
                Text("When you host: Co-op, Deathmatch, Team Deathmatch, Last Stand (Horde), Escape from Innsmouth and other arcade modes.")
                    .foregroundStyle(.secondary)
                Picker("Map", selection: $mapLevel) {
                    ForEach(HostCheck.maps, id: \.id) { entry in
                        Text(entry.name).tag(entry.id)
                    }
                }
                Text("When you host: the level everyone starts in. Players who join load the host's map.")
                    .foregroundStyle(.secondary)
                Picker("Difficulty", selection: $difficulty) {
                    Text("Easy").tag(1)
                    Text("Normal").tag(2)
                    Text("Hard").tag(3)
                    Text("Mythos").tag(4)
                }
                Text("When you host: everyone plays at this difficulty. Players who join get the host's.")
                    .foregroundStyle(.secondary)
                Toggle("Allow Mods", isOn: $allowMods)
                Text("When you host: off turns off everyone's mod packs while in multiplayer. On lets players keep their own mods.")
                    .foregroundStyle(.secondary)
                Toggle("Friendly Fire", isOn: $friendlyFire)
                Text("When you host: players' shots hurt each other. Off: shooting another player does nothing in co-op and on the same team.")
                    .foregroundStyle(.secondary)
                Toggle("Twice the Enemies", isOn: $coopEnemies)
                Text("When you host: each enemy a level adds comes twice, in every player's game.")
                    .foregroundStyle(.secondary)
            }
            Section {
                Toggle("Online Room (PsyNet)", isOn: $online)
                Text("When you host: players join with a room code through the PsyNet server, the community server DCotE shares " +
                     "with Psychonauts, with no port forwarding. The game's traffic through it is encrypted.")
                    .foregroundStyle(.secondary)
                Toggle("List Publicly", isOn: $listed)
                    .disabled(!online)
                Text("When you host online: your room and player name show in Public Games, and anyone can join. Off: only players with the room code.")
                    .foregroundStyle(.secondary)
                TextField("Room Name", text: $roomName, prompt: Text("The name in Public Games"))
                    .disabled(!online || !listed)
                TextField("PsyNet Server", text: $server, prompt: Text(PsyNet.defaultServer))
                    .focused($editingServer)
            } header: {
                Text("Online")
            }
            Section {
                LabeledContent {
                    HStack {
                        Button("Join") { join() }
                            .disabled(!model.canPlay || checking || !Self.usable(hostAddress))
                        Button("Host") { host() }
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
        .task { await updatePublic() }
        .alert("Multiplayer", isPresented: Binding(get: { problem != nil }, set: { if !$0 { problem = nil } })) {
            Button("OK") { problem = nil }
        } message: {
            Text(problem ?? "")
        }
    }

    private var serverText: String {
        let text = server.trimmingCharacters(in: .whitespaces)
        return text.isEmpty ? PsyNet.defaultServer : text
    }

    private func host() {
        if let why = HostCheck.checkPort() { problem = why; return }
        // PsyNet (#244): an online host gets a new room code each time; the game says when it had to change it
        let room = online ? PsyNet.newRoomCode() : ""
        if online, PsyNet.parseServer(serverText) == nil {
            problem = "The PsyNet server \(serverText) isn't an address. Use host:port, such as \(PsyNet.defaultServer)."
            return
        }
        roomServer = online ? serverText : ""
        if online { note = "Your room: \(room). Friends join with \(PsyNet.invite(room: room, server: serverText))." }
        let modsActive = allowMods && model.packs.contains(where: \.enabled)
        model.play(session: Recomp.multiplayerSession(role: "host", name: playerName, address: "", difficulty: difficulty,
                                                      friendlyFire: friendlyFire, coopEnemies: coopEnemies,
                                                      level: mapLevel, mode: mode, allowMods: allowMods,
                                                      modsActive: modsActive, room: room, server: online ? serverText : "",
                                                      listed: listed, roomName: roomName),
                   allowMods: allowMods)
    }

    /// Keeps Public Games current while the page shows: every 5 seconds, or 15 while another app is in front, and never
    /// while the game runs or the server is being typed.
    private func updatePublic() async {
        var asked = Date.distantPast
        while !Task.isCancelled {
            if !model.playing, !editingServer, Date().timeIntervalSince(asked) >= (NSApp.isActive ? 5 : 15) {
                asked = Date()
                await listPublic(asked: false)
            }
            try? await Task.sleep(for: .milliseconds(500))
        }
    }

    /// Asks the PsyNet server for its rooms, one question at a time. asked: with the Refresh button.
    private func listPublic(asked: Bool) async {
        guard !listing else { return }
        listing = true
        defer { listing = false }
        let from = serverText
        let result = await Task.detached { PsyNet.publicRooms(server: from) }.value
        publicMisses = result.problem == nil ? 0 : publicMisses + 1
        // one lost answer doesn't empty the list
        if result.problem != nil, !asked, publicMisses < 2, !publicRooms.isEmpty, from == publicServer { return }
        publicServer = from
        publicRooms = result.rooms.sorted { ($0.joinable ? 0 : 1, $0.code) < ($1.joinable ? 0 : 1, $1.code) }
        let totalPlayers = publicRooms.reduce(0) { $0 + max(0, $1.players) }
        model.onlinePlayers = result.problem == nil ? totalPlayers : nil
        let roomWord = publicRooms.count == 1 ? "public game" : "public games"
        publicNote = result.problem ?? (publicRooms.isEmpty
            ? "Connected to PsyNet (\(from)). No public games right now. Host one and it shows here."
            : "Connected to PsyNet (\(from)). \(PsyNet.onlinePlayersLabel(totalPlayers)) in \(publicRooms.count) \(roomWord).")
    }

    /// Checks that the host answers, then starts the game; else says why not, without starting it. A room code or an
    /// invite goes through the PsyNet server instead: the game takes the host's level and mode from its welcome.
    private func join() {
        let address = hostAddress.trimmingCharacters(in: .whitespaces)
        if let target = PsyNet.parseRoom(address, server: serverText) {
            guard PsyNet.parseServer(target.server) != nil else {
                problem = "The PsyNet server \(target.server) isn't an address. Use host:port, such as \(PsyNet.defaultServer)."
                return
            }
            roomServer = target.server
            note = "Joining room \(target.room) through the PsyNet server \(target.server)..."
            model.play(session: Recomp.multiplayerSession(role: "join", name: playerName, address: "",
                                                          room: target.room, server: target.server),
                       allowMods: false)
            return
        }
        checking = true
        note = "Checking the host at \(address)..."
        Task {
            let result = await Task.detached { HostCheck.check(address: address) }.value
            checking = false
            if let why = result.problem {
                note = nil
                problem = why
            } else if let info = result.info {
                note = "The host answered: \(info.answer). Starting the game..."
                let modsActive = info.allowMods && model.packs.contains(where: \.enabled)
                let session = Recomp.multiplayerSession(role: "join", name: playerName, address: address,
                                                        level: info.level, mode: info.mode,
                                                        allowMods: info.allowMods, modsActive: modsActive)
                model.play(session: session, allowMods: info.allowMods)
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
        if let room = values["room"], !room.isEmpty, values["state"] != "failed", values["state"] != "ended" {
            // PsyNet (#244): the room the game registered; its code changes when another game had it
            let from = roomServer.isEmpty ? serverText : roomServer
            switch values["directory"] ?? "" {
            case "unsupported":
                return "The PsyNet server \(from) doesn't take DCotE games. Its operator can add \"\(PsyNet.game)\" to its games."
            case "other game":
                return "Room \(room) is another game's room on the PsyNet server. Check the code with the host."
            case "no room":
                return "The PsyNet server has no room \(room) yet. Check the code with the host."
            case "no answer":
                return "Room \(room): friends join with \(PsyNet.invite(room: room, server: from)). The PsyNet server hasn't " +
                    "answered: it may be an older server, before psynet-server 2.0."
            case "refused":
                return "Room \(room): the PsyNet server refused it; the details are in " + engine.appending(path: "multiplayer.log").path + "."
            default:
                return "Room \(room): friends join with \(PsyNet.invite(room: room, server: from))."
            }
        }
        guard values["state"] == "failed" else { return nil }
        return "Last start failed: \(values["reason"] ?? "no reason given"). The details are in " +
            engine.appending(path: "multiplayer.log").path + "."
    }
}
