import Foundation

/// PsyNet (#244): room codes, invites and the public list on psynet-server (github.com/coreydwillis/psynet-server,
/// docs/protocol.md), the same as the Windows and Linux launchers. The game itself registers and joins rooms
/// (mp_net.h in DCoTE Recomp); the launcher only makes the codes and reads the list.
public enum PsyNet {
    public static let defaultServer = "2.31.227.157:27779"   // the community PsyNet server, shared with Psychonauts
    public static let game = "dcote"                         // this game's ID on psynet-server (MP_GAME in mp_net.h)
    public static let defaultPort: UInt16 = 27779
    static let roomWords = ["HOUSE", "DAGON", "REEF", "MARSH", "CRYPT", "ELDER", "YITH", "HYDRA", "DEVIL", "SHOAL", "ABYSS", "DEPTHS"]

    public struct Room: Sendable, Equatable, Identifiable {
        public let code: String
        public let players: Int
        public let maxPlayers: Int
        public let mode: String
        public let level: String
        public let host: String
        public let password: Bool
        public let name: String
        public let version: Int
        public var id: String { code }

        public var joinable: Bool {
            version == Int(HostCheck.protocolVersion) && !password && players < maxPlayers
        }

        public var summary: String {
            let modeName = HostCheck.modes.first { $0.id == mode }?.name ?? mode
            var text = "\(host): \(players)/\(maxPlayers) in \(level) (\(modeName))"
            if !name.isEmpty { text = "\(name), " + text }
            if version != Int(HostCheck.protocolVersion) { text += ", another version of the launcher" }
            else if password { text += ", password" }
            else if players >= maxPlayers { text += ", full" }
            return text
        }
    }

    public static func newRoomCode() -> String {
        "\(roomWords.randomElement()!)-\(Int.random(in: 100...999))"
    }

    public static func isRoomCode(_ text: String) -> Bool {
        text.range(of: #"^[A-Z]+-[0-9]{3}(-[0-9]{3})?$"#, options: .regularExpression) != nil
    }

    /// "host:port" or "host" to its parts, or nil.
    public static func parseServer(_ text: String) -> (host: String, port: UInt16)? {
        let trimmed = text.trimmingCharacters(in: .whitespaces)
        var host = trimmed
        var port = defaultPort
        if let colon = trimmed.lastIndex(of: ":") {
            host = String(trimmed[..<colon])
            guard let p = Int(trimmed[trimmed.index(after: colon)...]), (1...65535).contains(p) else { return nil }
            port = UInt16(p)
        }
        guard host.range(of: #"^[A-Za-z0-9.\-]{1,63}$"#, options: .regularExpression) != nil else { return nil }
        return (host, port)
    }

    /// A room code, or an invite "CODE@server", from what the player typed in Join, with its server; nil for an address.
    public static func parseRoom(_ text: String, server: String = defaultServer) -> (room: String, server: String)? {
        let trimmed = text.trimmingCharacters(in: .whitespaces)
        if let at = trimmed.firstIndex(of: "@") {
            let code = trimmed[..<at].uppercased()
            let where_ = String(trimmed[trimmed.index(after: at)...]).trimmingCharacters(in: .whitespaces)
            if isRoomCode(code), parseServer(where_) != nil { return (code, where_) }
        }
        return isRoomCode(trimmed.uppercased()) ? (trimmed.uppercased(), server) : nil
    }

    public static func invite(room: String, server: String) -> String { "\(room)@\(server)" }

    /// One "PSYRELAY1|LOBBY|code|ip|port|players|max|mode|level|host|password|name|version" line of LIST3, or nil.
    /// The server keeps "|" out of every field, so fields go by position; later servers may add fields after version.
    public static func parseLobby(_ line: String) -> Room? {
        let parts = line.split(separator: "|", omittingEmptySubsequences: false).map(String.init)
        guard parts.count >= 13, parts[0] == "PSYRELAY1", parts[1] == "LOBBY",
              let players = Int(parts[5]), let maxPlayers = Int(parts[6]), let version = Int(parts[12]) else { return nil }
        return Room(code: parts[2], players: players, maxPlayers: maxPlayers, mode: parts[7], level: parts[8], host: parts[9],
                    password: parts[10] == "1", name: parts[11], version: version)
    }

    /// The DCotE rooms in the server's public list (LIST3 with its challenge), or why not. Datagrams can be lost: when
    /// LIST_END counts more rooms than arrived, it asks once more and keeps both answers.
    public static func publicRooms(server: String = defaultServer, seconds: Double = 2) -> (rooms: [Room], problem: String?) {
        guard let parsed = parseServer(server) else {
            return ([], "The PsyNet server \(server) isn't an address. Use host:port, such as \(defaultServer).")
        }
        let host = parsed.host, port = parsed.port
        var hints = addrinfo()
        hints.ai_family = AF_INET
        hints.ai_socktype = SOCK_DGRAM
        var found: UnsafeMutablePointer<addrinfo>?
        guard getaddrinfo(host, String(port), &hints, &found) == 0, let info = found, let sa = info.pointee.ai_addr else {
            return ([], "The PsyNet server \(host) can't be found.")
        }
        var to = sockaddr_in()
        memcpy(&to, sa, MemoryLayout<sockaddr_in>.size)
        freeaddrinfo(info)
        let fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        guard fd >= 0 else { return ([], "The network can't be used: \(String(cString: strerror(errno))).") }
        defer { close(fd) }
        let size = socklen_t(MemoryLayout<sockaddr_in>.size)
        func send(_ text: String) -> Int {
            let bytes = Array(text.utf8)
            return withUnsafePointer(to: &to) {
                $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { sendto(fd, bytes, bytes.count, 0, $0, size) }
            }
        }
        var rooms: [String: Room] = [:]
        var order: [String] = []
        var answered = false
        var terminal: String?
        for _ in 0..<2 {
            if send("PSYRELAY1|LIST3|\(game)") < 0 {
                return ([], "Can't reach the PsyNet server \(server): \(String(cString: strerror(errno))).")
            }
            var count = -1
            let until = Date().addingTimeInterval(seconds)
            while Date() < until, count < 0, terminal == nil {
                var wait = pollfd(fd: fd, events: Int16(POLLIN), revents: 0)
                guard poll(&wait, 1, 50) > 0 else { continue }
                var d = [UInt8](repeating: 0, count: 2048)
                var from = sockaddr_in()
                var fromSize = size
                let got = withUnsafeMutablePointer(to: &from) {
                    $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { recvfrom(fd, &d, d.count, 0, $0, &fromSize) }
                }
                guard got > 0, from.sin_addr.s_addr == to.sin_addr.s_addr, from.sin_port == to.sin_port else { continue }
                let text = String(decoding: d[0..<got], as: UTF8.self)
                let parts = text.split(separator: "|", omittingEmptySubsequences: false).map(String.init)
                guard parts.count >= 2, parts[0] == "PSYRELAY1" else { continue }
                switch parts[1] {
                case "LIST_CHALLENGE" where parts.count == 3:
                    answered = true
                    if send("PSYRELAY1|LIST3|\(game)|\(parts[2])") < 0 {
                        return ([], "Can't reach the PsyNet server \(server): \(String(cString: strerror(errno))).")
                    }
                case "LOBBY":
                    answered = true
                    if let room = parseLobby(text) {
                        if rooms[room.code] == nil { order.append(room.code) }
                        rooms[room.code] = room
                    }
                case "LIST_END":
                    answered = true
                    count = parts.count > 2 ? Int(parts[2]) ?? rooms.count : rooms.count
                case "UNSUPPORTED_GAME", "UPDATE_REQUIRED", "ROOM_CLOSED", "INVALID_ROOM", "BLOCKED_NAME":
                    answered = true
                    terminal = parts[1]
                default:
                    break
                }
            }
            if terminal != nil || count < 0 || rooms.count >= count { break }
        }
        switch terminal {
        case "UNSUPPORTED_GAME":
            return ([], "The PsyNet server \(server) doesn't take DCotE games. Its operator can add \"\(game)\" to the server's games.")
        case "UPDATE_REQUIRED":
            return ([], "This launcher version is too old for the PsyNet server \(server). Update DCoTE Launcher to view public games.")
        case "ROOM_CLOSED":
            return ([], "The requested room on \(server) is closed.")
        case "INVALID_ROOM", "BLOCKED_NAME":
            return ([], "The PsyNet server \(server) rejected the request (\(terminal ?? "")).")
        default:
            break
        }
        if !answered {
            return ([], "No answer from the PsyNet server \(server). It may be an older PsyNet server (before psynet-server 2.0), " +
                    "or UDP to it is blocked on this network.")
        }
        return (order.compactMap { rooms[$0] }, nil)
    }

    public static func onlinePlayersLabel(_ players: Int) -> String {
        if players <= 0 { return t("home_online_none") }
        return players == 1 ? t("home_online_one") : t("home_online_many", players)
    }

    /// Total players across public DCotE rooms, or nil when the server did not answer.
    public static func onlinePlayerCount(server: String = defaultServer) -> Int? {
        let result = publicRooms(server: server, seconds: 1.2)
        guard result.problem == nil else { return nil }
        return result.rooms.reduce(0) { $0 + max(0, $1.players) }
    }
}
