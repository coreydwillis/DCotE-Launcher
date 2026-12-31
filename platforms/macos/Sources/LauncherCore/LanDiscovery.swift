import Foundation

public struct LanHost: Sendable, Equatable, Identifiable {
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
    public let lastSeen: TimeInterval

    public var id: String { "\(address):\(port)" }

    public var endpoint: String {
        port == Int(HostCheck.defaultPort) ? address : "\(address):\(port)"
    }

    private var validPort: Bool {
        (1024...65535).contains(port)
    }

    public var joinable: Bool {
        version == Int(HostCheck.protocolVersion) && validPort && !password && players < maxPlayers
    }

    public var actionLabel: String {
        if version != Int(HostCheck.protocolVersion) { return "Other version" }
        if !validPort { return "Invalid port" }
        if password { return "Password" }
        if players >= maxPlayers { return "Full" }
        return "Join"
    }

    public var summary: String {
        let modeName = HostCheck.modes.first { $0.id == mode }?.name ?? mode
        var text = "\(host): \(players)/\(maxPlayers) in \(level) (\(modeName))"
        if version != Int(HostCheck.protocolVersion) { text += ", another version of the launcher" }
        else if !validPort { text += ", invalid port" }
        else if password { text += ", password" }
        else if players >= maxPlayers { text += ", full" }
        return text
    }
}

/// Listens for DCOTELAN1 broadcasts on UDP port 39742 while Join a Game is open.
public final class LanListener {
    public static let defaultPort: UInt16 = 39742   // MP_LAN_PORT in mp_net.h
    public static let beaconHeader = "DCOTELAN1"

    private var fd: Int32 = -1
    private var hosts: [String: LanHost] = [:]

    public init() {}

    deinit {
        stop()
    }

    /// Parses one DCOTELAN1 beacon line, or returns nil when malformed.
    public static func parseBeacon(_ text: String, senderIP: String, now: TimeInterval = ProcessInfo.processInfo.systemUptime) -> LanHost? {
        let parts = text.split(separator: "|", omittingEmptySubsequences: false).map(String.init)
        guard (9...10).contains(parts.count), parts[0] == beaconHeader else { return nil }
        for field in parts[1...4] {
            guard !field.isEmpty, field.count <= 5,
                  field.unicodeScalars.allSatisfy({ $0.value >= 48 && $0.value <= 57 }) else { return nil }
        }
        guard let version = Int(parts[1]),
              let port = Int(parts[2]),
              let players = Int(parts[3]),
              let maxPlayers = Int(parts[4]),
              (1...65535).contains(port),
              maxPlayers >= 1,
              players <= maxPlayers else { return nil }
        let mode = parts[5], level = parts[6], host = parts[7], pw = parts[8]
        let name = parts.count == 10 ? parts[9] : ""
        guard mode.count < 24, level.count < 24, !host.isEmpty, host.count < 24,
              pw == "0" || pw == "1", name.count < 49 else { return nil }
        for field in parts[5...] {
            if field.unicodeScalars.contains(where: { $0.value < 32 || $0.value == 127 }) { return nil }
        }
        return LanHost(address: senderIP, port: port, version: version, players: players, maxPlayers: maxPlayers,
                       mode: mode, level: level, host: host, password: pw == "1", name: name, lastSeen: now)
    }

    public var boundPort: UInt16 {
        guard fd >= 0 else { return 0 }
        var addr = sockaddr_in()
        var len = socklen_t(MemoryLayout<sockaddr_in>.size)
        let r = withUnsafeMutablePointer(to: &addr) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { getsockname(fd, $0, &len) }
        }
        return r == 0 ? UInt16(bigEndian: addr.sin_port) : 0
    }

    @discardableResult
    public func start(port: UInt16 = defaultPort) -> Bool {
        stop()
        let sock = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        guard sock >= 0 else { return false }
        var yes: Int32 = 1
        setsockopt(sock, SOL_SOCKET, SO_REUSEADDR, &yes, socklen_t(MemoryLayout<Int32>.size))
        setsockopt(sock, SOL_SOCKET, SO_REUSEPORT, &yes, socklen_t(MemoryLayout<Int32>.size))
        let flags = fcntl(sock, F_GETFL, 0)
        if flags >= 0 { _ = fcntl(sock, F_SETFL, flags | O_NONBLOCK) }
        var at = sockaddr_in()
        at.sin_family = sa_family_t(AF_INET)
        at.sin_port = port.bigEndian
        at.sin_addr.s_addr = INADDR_ANY
        let bound = withUnsafePointer(to: &at) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { Darwin.bind(sock, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        guard bound == 0 else {
            close(sock)
            return false
        }
        fd = sock
        return true
    }

    public func stop() {
        if fd >= 0 {
            close(fd)
            fd = -1
        }
    }

    func recordForTesting(_ host: LanHost) {
        hosts[host.id] = host
    }

    public func poll(timeout: TimeInterval = 5.0, now: TimeInterval = ProcessInfo.processInfo.systemUptime) -> [LanHost] {
        if fd >= 0 {
            var buf = [UInt8](repeating: 0, count: 512)
            while true {
                var from = sockaddr_in()
                var fromSize = socklen_t(MemoryLayout<sockaddr_in>.size)
                let got = withUnsafeMutablePointer(to: &from) {
                    $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { recvfrom(fd, &buf, buf.count, 0, $0, &fromSize) }
                }
                if got <= 0 { break }
                var ipBuf = [CChar](repeating: 0, count: Int(INET_ADDRSTRLEN))
                var addr = from.sin_addr
                guard inet_ntop(AF_INET, &addr, &ipBuf, socklen_t(INET_ADDRSTRLEN)) != nil else { continue }
                let senderIP = String(cString: ipBuf)
                let text = String(decoding: buf[0..<got], as: UTF8.self)
                if let host = Self.parseBeacon(text, senderIP: senderIP, now: now) {
                    hosts[host.id] = host
                }
            }
        }
        hosts = hosts.filter { now - $0.value.lastSeen <= timeout }
        return hosts.values.sorted { ($0.lastSeen, $1.address) > ($1.lastSeen, $0.address) }
    }
}
