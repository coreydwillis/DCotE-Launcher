import Foundation

/// LAN game finding (#245): hosts' games broadcast a one-line beacon on UDP port 39742 (mp_beacon_text in DCoTE
/// Recomp's mp_net.h), and the Multiplayer page lists what it hears, the same as the Windows and Linux launchers.
public struct LanGame: Sendable, Equatable, Identifiable {
    public static let port: UInt16 = 39742   // MP_LAN_PORT in mp_net.h
    public static let forget: TimeInterval = 5

    public let address: String
    public let port: Int
    public let version: Int
    public let players: Int
    public let maxPlayers: Int
    public let mode: String
    public let level: String
    public let host: String
    public let password: Bool
    public let name: String
    public var id: String { "\(address):\(port)" }

    public var joinable: Bool {
        version == Int(HostCheck.protocolVersion) && !password && players < maxPlayers
    }

    public var title: String { name.isEmpty ? "\(host)'s game" : name }

    public var summary: String {
        let modeName = HostCheck.modes.first { $0.id == mode }?.name ?? mode
        var text = "\(host): \(players)/\(maxPlayers) in \(level) (\(modeName)), at \(address)"
        if version != Int(HostCheck.protocolVersion) { text += ", another version of the launcher" }
        else if password { text += ", password" }
        else if players >= maxPlayers { text += ", full" }
        return text
    }

    /// One "DCOTELAN1|version|port|players|max|mode|level|host|password|name" beacon, or nil.
    public static func parse(_ text: String, address: String) -> LanGame? {
        let parts = text.split(separator: "|", omittingEmptySubsequences: false).map(String.init)
        guard parts.count >= 9, parts[0] == "DCOTELAN1" else { return nil }
        var numbers: [Int] = []
        for field in parts[1...4] {
            guard !field.isEmpty, field.count <= 5, field.allSatisfy({ $0.isASCII && $0.isNumber }), let value = Int(field) else { return nil }
            numbers.append(value)
        }
        let name = parts.count > 9 ? String(parts[9].prefix(48)) : ""
        guard (1...65535).contains(numbers[1]), numbers[3] >= 1, numbers[2] <= numbers[3], !parts[7].isEmpty,
              parts[8] == "0" || parts[8] == "1", parts[5].count <= 23, parts[6].count <= 23, parts[7].count <= 23,
              !(parts[5] + parts[6] + parts[7] + name).unicodeScalars.contains(where: { $0.value < 32 || $0.value == 127 }) else { return nil }
        return LanGame(address: address, port: numbers[1], version: numbers[0], players: numbers[2], maxPlayers: numbers[3],
                       mode: parts[5], level: parts[6], host: parts[7], password: parts[8] == "1", name: name)
    }
}

/// Listens for beacons while the Multiplayer page is open; games() lists the hosts heard lately, newest first.
public final class LanListener {
    private var fd: Int32 = -1
    private var heard: [String: (time: Date, game: LanGame)] = [:]
    public private(set) var problem: String?

    public init(port: UInt16 = LanGame.port) {
        fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        guard fd >= 0 else { problem = "Can't listen for games on this network."; return }
        var on: Int32 = 1
        setsockopt(fd, SOL_SOCKET, SO_REUSEADDR, &on, socklen_t(MemoryLayout<Int32>.size))
        setsockopt(fd, SOL_SOCKET, SO_REUSEPORT, &on, socklen_t(MemoryLayout<Int32>.size))
        var at = sockaddr_in()
        at.sin_family = sa_family_t(AF_INET)
        at.sin_port = port.bigEndian
        at.sin_addr.s_addr = INADDR_ANY
        let bound = withUnsafePointer(to: &at) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { Darwin.bind(fd, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        if bound != 0 {
            problem = "Can't listen for games on this network (UDP port \(port)): \(String(cString: strerror(errno)))."
            close(fd)
            fd = -1
            return
        }
        _ = fcntl(fd, F_SETFL, fcntl(fd, F_GETFL, 0) | O_NONBLOCK)
    }

    deinit { if fd >= 0 { close(fd) } }

    /// The port this listener got, for tests that ask for any free one.
    public var boundPort: UInt16 {
        var at = sockaddr_in()
        var size = socklen_t(MemoryLayout<sockaddr_in>.size)
        _ = withUnsafeMutablePointer(to: &at) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { getsockname(fd, $0, &size) }
        }
        return UInt16(bigEndian: at.sin_port)
    }

    public func games(now: Date = Date()) -> [LanGame] {
        var d = [UInt8](repeating: 0, count: 512)
        for _ in 0..<64 where fd >= 0 {
            var from = sockaddr_in()
            var size = socklen_t(MemoryLayout<sockaddr_in>.size)
            let got = withUnsafeMutablePointer(to: &from) {
                $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { recvfrom(fd, &d, d.count, 0, $0, &size) }
            }
            guard got > 0 else { break }
            let address = String(cString: inet_ntoa(from.sin_addr))
            if let game = LanGame.parse(String(decoding: d[0..<got], as: UTF8.self), address: address) {
                heard[game.id] = (now, game)
            }
        }
        heard = heard.filter { now.timeIntervalSince($0.value.time) <= LanGame.forget }
        return heard.values.sorted { $0.time > $1.time }.map(\.game)
    }
}
