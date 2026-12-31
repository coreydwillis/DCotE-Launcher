import AppKit
import LauncherCore
import SwiftUI

/// The Multiplayer (Preview) page: Join/Host switcher with live PsyNet Public Games,
/// local network (LAN) discovery on UDP 39742, and Brain Tumbler-style hosting rules.
struct MultiplayerPage: View {
    /// A host address to join: a name or an IP address, with nothing the session file can't hold.
    static func usable(_ address: String) -> Bool {
        let target = address.trimmingCharacters(in: .whitespaces)
        return !target.isEmpty && !target.contains { $0.isWhitespace || $0 == "=" }
    }

    private static let whoChoices: [(id: String, label: String)] = [
        ("anyone", "Anyone Online (Public)"),
        ("friends", "Friends I Invite (Room Code)"),
        ("network", "My Network Only (LAN)"),
    ]
    private static let whoHelp: [String: String] = [
        "anyone": "Your room is listed in Public Games on PsyNet, and anyone can join.",
        "friends": "Online via PsyNet, not in Public Games. Friends join with your room code or invite.",
        "network": "People on the same local network find your game automatically in Join a Game, Local Network (LAN).",
    ]
    private static let scoreChoices: [(value: Int, label: String)] = [
        (0, "Mode Default"), (3, "3"), (5, "5"), (10, "10"), (15, "15"), (20, "20"),
        (30, "30"), (50, "50"), (60, "60"), (100, "100"), (150, "150"), (200, "200"),
    ]
    private static let timeChoices: [(value: Int, label: String)] = [
        (0, "Mode Default"), (180, "3 minutes"), (300, "5 minutes"),
        (600, "10 minutes"), (900, "15 minutes"), (1200, "20 minutes"),
    ]
    private static let livesChoices: [(value: Int, label: String)] = [
        (0, "Mode Default (3)"), (1, "1"), (2, "2"), (3, "3"), (5, "5"), (10, "10"),
    ]

    @Environment(LauncherModel.self) private var model
    @AppStorage("multiplayerName") private var playerName = "Player"   // not the account's name: a listed room shows it to everyone
    @AppStorage("multiplayerAddress") private var hostAddress = ""
    @AppStorage("multiplayerMode") private var mode = "coop"
    @AppStorage("multiplayerMap") private var mapLevel = "01_HOUSE"
    @AppStorage("multiplayerDifficulty") private var difficulty = 2
    @AppStorage("multiplayerCoopSlot") private var coopSlot = 0
    @AppStorage("multiplayerAllowMods") private var allowMods = false
    @AppStorage("multiplayerFriendlyFire") private var friendlyFire = false
    @AppStorage("multiplayerCoopEnemies") private var coopEnemies = false
    @AppStorage("multiplayerWhoCanJoin") private var whoCanJoin = ""
    @AppStorage("multiplayerOnline") private var online = true
    @AppStorage("multiplayerListed") private var listed = true
    @AppStorage("multiplayerRoomName") private var roomName = ""
    @AppStorage("multiplayerServer") private var server = PsyNet.defaultServer
    @AppStorage("multiplayerRoomServer") private var roomServer = ""   // the last room's: an invite can name another one
    @AppStorage("multiplayerWeaponSet") private var weaponSet = "default"
    @AppStorage("multiplayerScoreLimit") private var scoreLimit = 0
    @AppStorage("multiplayerTimeLimit") private var timeLimit = 0
    @AppStorage("multiplayerLives") private var lives = 0

    @State private var publicRooms: [PsyNet.Room] = []
    @State private var publicNote: String? = "Checking PsyNet server (\(PsyNet.defaultServer))..."
    @State private var publicServer = PsyNet.defaultServer   // the server the list came from
    @State private var publicMisses = 0                      // questions in a row with no answer
    @State private var listing = false
    @State private var lanHosts: [LanHost] = []
    @FocusState private var editingServer: Bool
    @State private var checking = false
    @State private var confirmingReset = false
    @State private var note: String?
    @State private var problem: String?

    private var effectiveWho: String {
        if Self.whoChoices.contains(where: { $0.id == whoCanJoin }) { return whoCanJoin }
        if !online { return "network" }
        return listed ? "anyone" : "friends"
    }

    private var whoBinding: Binding<String> {
        Binding(
            get: { effectiveWho },
            set: { next in
                whoCanJoin = next
                online = next != "network"
                listed = next == "anyone"
            }
        )
    }

    var body: some View {
        @Bindable var model = model
        Form {
            Section {
                Text("Up to 8 players across Windows, macOS and Linux. After Start Hosting, wait at the main menu until another player joins.")
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
                Picker("Multiplayer Mode", selection: $model.multiplayerTab) {
                    Text("Join a Game").tag("join")
                    Text("Host a Game").tag("host")
                }
                .pickerStyle(.segmented)
                .labelsHidden()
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
            if model.multiplayerTab == "host" {
                hostSections
            } else {
                joinSections
            }
            Section {
                LabeledContent {
                    Button("Teleport to Player") { catchUp() }
                        .disabled(!model.playing)
                } label: {
                    Text("Catch Up")
                    Text("Go to where another player is, such as past a door that closed behind you. Or press F10 in the game.")
                        .foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
        }
        .formStyle(.grouped)
        .task { await updatePublic() }
        .task(id: model.multiplayerTab == "join") { await updateLan() }
        .alert("Multiplayer", isPresented: Binding(get: { problem != nil }, set: { if !$0 { problem = nil } })) {
            Button("OK") { problem = nil }
        } message: {
            Text(problem ?? "")
        }
        .alert("Reset Hosting", isPresented: $confirmingReset) {
            Button("Reset", role: .destructive) { resetHosting() }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Restore hosting options on this tab back to defaults? Your Player Name will be kept.")
        }
    }

    @ViewBuilder
    private var joinSections: some View {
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
                    Text(room.name.isEmpty ? room.code : room.name)
                    Text(room.summary).foregroundStyle(.secondary)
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
            if lanHosts.isEmpty {
                Text("Listening for games on your local network (UDP \(String(LanListener.defaultPort)))...")
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            } else {
                ForEach(lanHosts) { host in
                    LabeledContent {
                        Button(host.actionLabel) {
                            hostAddress = host.endpoint
                            join()
                        }
                        .disabled(!model.canPlay || checking || !host.joinable)
                    } label: {
                        Text(host.name.isEmpty ? host.host : host.name)
                        Text("\(host.summary). \(host.endpoint).").foregroundStyle(.secondary)
                    }
                }
            }
        } header: {
            Text("Local Network (LAN)")
        } footer: {
            Text("Games hosted on your local network appear here automatically while this tab is open.")
        }
        Section {
            TextField("Host Address or Room Code", text: $hostAddress,
                      prompt: Text("An address, a room code, or an invite (CODE@server)"))
            TextField("PsyNet Server", text: $server, prompt: Text(PsyNet.defaultServer))
                .focused($editingServer)
            LabeledContent {
                Button("Join Game") { join() }
                    .buttonStyle(.borderedProminent)
                    .disabled(!model.canPlay || checking || !Self.usable(hostAddress))
            } label: {
                Text("Direct Join")
                Text("Checks that the host answers before starting the game.")
                    .foregroundStyle(.secondary)
            }
        } header: {
            Text("Join by Address or Room Code")
        }
    }

    @ViewBuilder
    private var hostSections: some View {
        Section {
            LabeledContent {
                HStack {
                    Button("Reset Hosting") { confirmingReset = true }
                    Button("Start Hosting") { host() }
                        .buttonStyle(.borderedProminent)
                        .disabled(!model.canPlay || checking)
                }
            } label: {
                Text("Host a Game")
                let mine = Recomp.localAddresses()
                Text((mine.isEmpty ? "" : "Your address: \(mine.joined(separator: ", ")). ") +
                     "Hosting uses UDP port \(String(Recomp.multiplayerPort)) (and UDP \(String(LanListener.defaultPort)) for LAN discovery).")
                    .textSelection(.enabled)
            }
        }
        Section {
            Picker("Mode", selection: $mode) {
                ForEach(HostCheck.modes, id: \.id) { entry in
                    Text(entry.name).tag(entry.id)
                }
            }
            Text("Game mode when you host.").foregroundStyle(.secondary)
            Picker("Map", selection: $mapLevel) {
                ForEach(HostCheck.maps, id: \.id) { entry in
                    Text(entry.name).tag(entry.id)
                }
            }
            Text("Starting level. Players who join load the host's map.").foregroundStyle(.secondary)
            Picker("Difficulty", selection: $difficulty) {
                Text("Easy").tag(1)
                Text("Normal").tag(2)
                Text("Hard").tag(3)
                Text("Mythos").tag(4)
            }
            Text("Everyone plays at this difficulty.").foregroundStyle(.secondary)
            if mode == "coop" {
                Picker("Co-op Save Slot", selection: $coopSlot) {
                    ForEach(Recomp.coopSaveSlotLabels(folder: model.gameFolder?.appending(path: "Engine")), id: \.slot) { item in
                        Text(item.label).tag(item.slot)
                    }
                }
                Text("Reserves a shared world slot (1 to 3) for the host co-op save store.").foregroundStyle(.secondary)
            }
        } header: {
            Text("Game")
        }
        Section {
            Picker("Who Can Join", selection: whoBinding) {
                ForEach(Self.whoChoices, id: \.id) { choice in
                    Text(choice.label).tag(choice.id)
                }
            }
            if let help = Self.whoHelp[effectiveWho] {
                Text(help).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            }
            TextField("Room Name", text: $roomName, prompt: Text("Shown in Public Games and LAN discovery"))
            if effectiveWho != "network" {
                TextField("PsyNet Server", text: $server, prompt: Text(PsyNet.defaultServer))
                    .focused($editingServer)
            }
        } header: {
            Text("Room")
        }
        Section {
            Picker("Weapon Set", selection: $weaponSet) {
                ForEach(HostCheck.weaponSets, id: \.id) { entry in
                    Text(entry.name).tag(entry.id)
                }
            }
            Text("Starting weapons granted each round or match.").foregroundStyle(.secondary)
            if HostCheck.scoreLimitModes.contains(mode) {
                Picker("Score Limit", selection: $scoreLimit) {
                    ForEach(Self.scoreChoices, id: \.value) { choice in
                        Text(choice.label).tag(choice.value)
                    }
                }
                Text("Target score to win the match.").foregroundStyle(.secondary)
            }
            if mode != "coop", mode != "last_stand" {
                Picker("Time Limit", selection: $timeLimit) {
                    ForEach(Self.timeChoices, id: \.value) { choice in
                        Text(choice.label).tag(choice.value)
                    }
                }
                Text("Maximum match length.").foregroundStyle(.secondary)
            }
            if mode == "elimination" {
                Picker("Lives", selection: $lives) {
                    ForEach(Self.livesChoices, id: \.value) { choice in
                        Text(choice.label).tag(choice.value)
                    }
                }
                Text("Lives per player in Elimination.").foregroundStyle(.secondary)
            }
            Toggle("Allow Mods", isOn: $allowMods)
            Text("Off turns off everyone's mod packs while in multiplayer. On lets players keep their own mods.")
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            if HostCheck.friendlyFireModes.contains(mode) {
                Toggle("Friendly Fire", isOn: $friendlyFire)
                Text("Players' shots hurt each other. Off disables team damage.")
                    .foregroundStyle(.secondary)
            }
            if HostCheck.coopEnemiesModes.contains(mode) {
                Toggle("Twice the Enemies", isOn: $coopEnemies)
                Text("Each enemy a level adds comes twice in every player's game.")
                    .foregroundStyle(.secondary)
            }
        } header: {
            Text("Match Rules")
        }
    }

    private var serverText: String {
        let text = server.trimmingCharacters(in: .whitespaces)
        return text.isEmpty ? PsyNet.defaultServer : text
    }

    private func resetHosting() {
        mode = "coop"
        mapLevel = "01_HOUSE"
        difficulty = 2
        coopSlot = 0
        whoCanJoin = "anyone"
        online = true
        listed = true
        roomName = ""
        server = PsyNet.defaultServer
        weaponSet = "default"
        scoreLimit = 0
        timeLimit = 0
        lives = 0
        allowMods = false
        friendlyFire = false
        coopEnemies = false
    }

    private func host() {
        if let why = HostCheck.checkPort() { problem = why; return }
        let isOnline = effectiveWho != "network"
        let isListed = effectiveWho == "anyone"
        let room = isOnline ? PsyNet.newRoomCode() : ""
        if isOnline, PsyNet.parseServer(serverText) == nil {
            problem = "The PsyNet server \(serverText) isn't an address. Use host:port, such as \(PsyNet.defaultServer)."
            return
        }
        online = isOnline
        listed = isListed
        whoCanJoin = effectiveWho
        roomServer = isOnline ? serverText : ""
        if isOnline { note = "Your room: \(room). Friends join with \(PsyNet.invite(room: room, server: serverText))." }
        else { note = "Hosting on your local network. Friends can find you in Join a Game, Local Network (LAN)." }
        let modsActive = allowMods && model.packs.contains(where: \.enabled)
        model.play(session: Recomp.multiplayerSession(role: "host", name: playerName, address: "", difficulty: difficulty,
                                                      friendlyFire: friendlyFire, coopEnemies: coopEnemies,
                                                      level: mapLevel, mode: mode, allowMods: allowMods,
                                                      modsActive: modsActive, room: room, server: isOnline ? serverText : "",
                                                      listed: isListed, roomName: roomName,
                                                      weaponSet: weaponSet, scoreLimit: scoreLimit,
                                                      timeLimit: timeLimit, lives: lives, coopSlot: coopSlot),
                   allowMods: allowMods)
    }

    /// Keeps Public Games current while Join a Game shows: every 5 seconds, or 15 while another app is in front,
    /// and never while the game runs or the server is being typed.
    private func updatePublic() async {
        guard model.options.snapshot == nil else { return }
        var asked = Date.distantPast
        while !Task.isCancelled {
            if model.multiplayerTab == "join", !model.playing, !editingServer,
               Date().timeIntervalSince(asked) >= (NSApp.isActive ? 5 : 15) {
                asked = Date()
                await listPublic(asked: false)
            }
            try? await Task.sleep(for: .milliseconds(500))
        }
    }

    /// Listens for DCOTELAN1 broadcasts on UDP 39742 while Join a Game is open.
    private func updateLan() async {
        guard model.multiplayerTab == "join", model.demo == nil, model.options.snapshot == nil else {
            lanHosts = []
            return
        }
        let listener = LanListener()
        defer { listener.stop() }
        guard listener.start() else { return }
        while !Task.isCancelled {
            if !model.playing {
                let hosts = listener.poll(timeout: 5.0)
                if hosts.map(\.id) != lanHosts.map(\.id) || hosts.map(\.summary) != lanHosts.map(\.summary) || hosts.map(\.name) != lanHosts.map(\.name) {
                    lanHosts = hosts
                }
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
        guard let target = HostCheck.parseAddress(address) else {
            problem = "Enter a host address (with optional :port between 1024 and 65535) or a room code to join."
            return
        }
        let targetHost = target.host
        let targetPort = target.port
        checking = true
        note = "Checking the host at \(address)..."
        Task {
            let result = await Task.detached { HostCheck.check(address: targetHost, port: targetPort) }.value
            checking = false
            if let why = result.problem {
                note = nil
                problem = why
            } else if let info = result.info {
                note = "The host answered: \(info.answer). Starting the game..."
                let modsActive = info.allowMods && model.packs.contains(where: \.enabled)
                let session = Recomp.multiplayerSession(role: "join", name: playerName, address: targetHost,
                                                        level: info.level, mode: info.mode,
                                                        allowMods: info.allowMods, modsActive: modsActive,
                                                        port: Int(targetPort))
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
