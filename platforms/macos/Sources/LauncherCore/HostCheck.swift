import Foundation

/// Before Join: asks the host whether it is there, with the PING of DCoTE Recomp's mp_net.h, the same as the Windows and
/// Linux launchers. This is also what makes macOS ask for the Local Network permission while the launcher is in front,
/// and not later behind the game.
public enum HostCheck {
    public static let protocolVersion: UInt8 = 12   // MP_VERSION in mp_net.h
    public static let defaultPort: UInt16 = 39741

    /// Parses a direct-join "host" or "host:port" target (port must be in 1024...65535), or returns nil.
    public static func parseAddress(_ text: String, defaultPort: UInt16 = defaultPort) -> (host: String, port: UInt16)? {
        let trimmed = text.trimmingCharacters(in: .whitespaces)
        guard !trimmed.isEmpty,
              !trimmed.contains(where: { $0.isWhitespace || $0 == "=" }) else { return nil }
        if let colon = trimmed.lastIndex(of: ":") {
            let host = String(trimmed[..<colon])
            let portText = String(trimmed[trimmed.index(after: colon)...])
            guard !host.isEmpty, !host.contains(":"),
                  !portText.isEmpty, portText.count <= 5,
                  portText.unicodeScalars.allSatisfy({ $0.value >= 48 && $0.value <= 57 }),
                  let port = UInt16(portText),
                  (1024...65535).contains(port) else { return nil }
            return (host, port)
        }
        return (trimmed, defaultPort)
    }

    public struct HostInfo: Sendable, Equatable {
        public let answer: String
        public let level: String
        public let mode: String
        public let allowMods: Bool
        public let maxPlayers: Int

        public init(answer: String, level: String, mode: String, allowMods: Bool, maxPlayers: Int) {
            self.answer = answer
            self.level = level
            self.mode = mode
            self.allowMods = allowMods
            self.maxPlayers = maxPlayers
        }
    }

    public static let modes: [(id: String, name: String)] = [
        ("coop", "Co-op"),
        ("deathmatch", "Deathmatch"),
        ("tdm", "Team Deathmatch"),
        ("elimination", "Elimination"),
        ("relic_hunt", "Relic Hunt"),
        ("relic_keeper", "Relic Keeper"),
        ("zones", "Zones"),
        ("contagion", "Contagion"),
        ("hunted", "Hunted"),
        ("tribute", "Tribute"),
        ("bloodthirst", "Bloodthirst"),
        ("raid", "Raid"),
        ("last_stand", "Last Stand (Horde)"),
        ("escape", "Escape from Innsmouth"),
    ]

    public static let maps: [(id: String, name: String)] = [
        ("01_HOUSE", "01 House"),
        ("02_STREETS_ONE", "02 Innsmouth Streets"),
        ("04_JAIL_BREAK", "04 Jail Break"),
        ("05_STREETS_THREE", "05 Streets Three"),
        ("06_REFINERY", "06 Refinery"),
        ("07_ESOTERIC_ORDER", "07 Esoteric Order"),
        ("08_BOAT", "08 Urania Boat"),
        ("10_AIR_FILLED_TUNNELS", "10 Air-Filled Tunnels"),
    ]

    public static let weaponSets: [(id: String, name: String)] = [
        ("default", "Level Default"),
        ("pistols", "Pistols"),
        ("shotguns", "Shotguns"),
        ("rifles", "Rifles"),
        ("thompsons", "Tommy Guns"),
        ("melee", "Melee Only"),
        ("all", "All Weapons"),
    ]

    public static let scoreLimitModes: Set<String> = [
        "deathmatch", "tdm", "relic_hunt", "relic_keeper", "zones", "hunted", "tribute", "bloodthirst", "raid",
    ]
    public static let friendlyFireModes: Set<String> = [
        "coop", "tdm", "relic_hunt", "zones", "raid", "last_stand", "escape",
    ]
    public static let coopEnemiesModes: Set<String> = ["coop", "last_stand", "escape"]

    /// (nil, HostInfo) when the host answered, else (why not, nil), for the player.
    public static func check(address: String, port: UInt16 = 39741, seconds: Double = 3) -> (problem: String?, info: HostInfo?) {
        var hints = addrinfo()
        hints.ai_family = AF_INET
        hints.ai_socktype = SOCK_DGRAM
        var found: UnsafeMutablePointer<addrinfo>?
        guard getaddrinfo(address, String(port), &hints, &found) == 0, let info = found, let sa = info.pointee.ai_addr else {
            return ("The address \(address) can't be found. Type the address the host's launcher shows.", nil)
        }
        var to = sockaddr_in()
        memcpy(&to, sa, MemoryLayout<sockaddr_in>.size)
        freeaddrinfo(info)
        let fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        guard fd >= 0 else { return ("The network can't be used: \(String(cString: strerror(errno))).", nil) }
        defer { close(fd) }
        let ping: [UInt8] = Array("DCMP".utf8) + [protocolVersion, 7, 0xFF, 0, 0, 0, 0, 0, 1, 0, 0, 0]
        let size = socklen_t(MemoryLayout<sockaddr_in>.size)
        let until = Date().addingTimeInterval(seconds)
        var sent = Date.distantPast
        var denied = false
        while Date() < until {
            if Date().timeIntervalSince(sent) >= 0.25 {
                let r = withUnsafePointer(to: &to) {
                    $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { sendto(fd, ping, ping.count, 0, $0, size) }
                }
                if r < 0 {
                    let e = errno
                    // macOS refuses sends on the local network until the player allows it (or after "Don't Allow")
                    if e == EHOSTUNREACH || e == EPERM { denied = true }
                    else if e != ECONNREFUSED { return ("Can't send to \(address): \(String(cString: strerror(e))).", nil) }
                }
                sent = Date()
            }
            var wait = pollfd(fd: fd, events: Int16(POLLIN), revents: 0)
            guard poll(&wait, 1, 50) > 0 else { continue }
            var d = [UInt8](repeating: 0, count: 512)
            var from = sockaddr_in()
            var fromSize = size
            let got = withUnsafeMutablePointer(to: &from) {
                $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { recvfrom(fd, &d, d.count, 0, $0, &fromSize) }
            }
            guard got >= 16, from.sin_addr.s_addr == to.sin_addr.s_addr, from.sin_port == to.sin_port,
                  d[0..<4].elementsEqual("DCMP".utf8) else { continue }
            if d[5] == 3 && got == 17 {
                switch d[16] {
                case 3: return ("The host at \(address) has another version of the launcher. Every player needs the same version.", nil)
                case 1: return ("The game at \(address) is full.", nil)
                case 5: return ("The host at \(address) does not allow mods. Turn off mods and try again.", nil)
                default: return ("The host at \(address) refused to play together.", nil)
                }
            }
            if d[4] == protocolVersion && d[5] == 8 && got == 16 + 1 + 24 + 4 {
                let rawLevel = String(decoding: d[17..<41].prefix { $0 != 0 }, as: UTF8.self)
                let level = rawLevel.isEmpty ? "01_HOUSE" : rawLevel
                let difficulties = ["", "Easy", "Normal", "Hard", "Mythos"]
                let on = (1...4).contains(d[41]) ? ", on \(difficulties[Int(d[41])])" : ""
                let allowMods = (d[42] & 1) != 0
                let modeIdx = Int(d[43]) < modes.count ? Int(d[43]) : 0
                let modeEntry = modes[modeIdx]
                let maxPlayers = d[44] > 0 ? Int(d[44]) : 8
                let modsNote = allowMods ? "mods allowed" : "mods off"
                let summary = "\(d[16])/\(maxPlayers) \(d[16] == 1 ? "player" : "players") in \(level) (\(modeEntry.name), \(modsNote))\(on)"
                return (nil, HostInfo(answer: summary, level: level, mode: modeEntry.id, allowMods: allowMods, maxPlayers: maxPlayers))
            }
        }
        if denied {
            return ("macOS doesn't let the launcher reach \(address) yet. If macOS just asked, click Allow, then Join again. " +
                    "Otherwise open System Settings > Privacy & Security > Local Network, turn on Dark Corners of the Earth " +
                    "Launcher, and click Join again.", nil)
        }
        return ("No answer from a host at \(address). Check that the host has clicked Host and its game is running, that the " +
                "address is right, that everyone has this version of the launcher, and that the host's firewall lets the game " +
                "use UDP port \(port). Over the internet, the host forwards that port, or both use a VPN such as Tailscale.", nil)
    }

    /// Before Host: nil when this computer can host, else why not.
    public static func checkPort(_ port: UInt16 = 39741) -> String? {
        let fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP)
        guard fd >= 0 else { return nil }
        defer { close(fd) }
        var at = sockaddr_in()
        at.sin_family = sa_family_t(AF_INET)
        at.sin_port = port.bigEndian
        at.sin_addr.s_addr = INADDR_ANY
        let r = withUnsafePointer(to: &at) {
            $0.withMemoryRebound(to: sockaddr.self, capacity: 1) { Darwin.bind(fd, $0, socklen_t(MemoryLayout<sockaddr_in>.size)) }
        }
        return r == 0 ? nil : "UDP port \(port) is in use on this computer. Is a game already hosting here? Close it and try again."
    }
}
