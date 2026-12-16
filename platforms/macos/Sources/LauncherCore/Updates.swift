import Foundation

/// Asks GitHub for the newest release. Nothing about the player is sent. SelfUpdate installs it when the player says so.
public enum Updates {
    public static let repo = "https://github.com/coreydwillis/DCotE-Launcher"
    private static let latest = URL(string: "https://api.github.com/repos/coreydwillis/DCotE-Launcher/releases/latest")!

    /// The Mac download of a release, as GitHub lists it.
    public struct Asset: Sendable, Equatable {
        public let name: String
        public let url: URL
        /// lowercase hex, from GitHub's digest of the file
        public let sha256: String
        public let size: Int
    }

    public struct Release: Sendable {
        public let version: String
        public let page: URL
        /// nil: this release can't be installed from the launcher, only from its page
        public let file: Asset?
    }

    /// 0.10.0 is newer than 0.9.1
    public static func isNewer(_ a: String, than b: String) -> Bool {
        a.compare(b, options: .numeric) == .orderedDescending
    }

    public static func newest() async throws -> Release {
        var request = URLRequest(url: latest, timeoutInterval: 15)
        request.setValue("DCoTE-Launcher", forHTTPHeaderField: "User-Agent")
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        let (data, response) = try await URLSession.shared.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw URLError(.badServerResponse) }
        return try release(from: data)
    }

    /// GitHub's answer for releases/latest. That never lists a draft or a pre-release, so the single-system test builds
    /// (v0.6.9-macos.17) aren't offered; a version with a dash is refused here as well.
    public static func release(from data: Data) throws -> Release {
        guard let doc = try JSONSerialization.jsonObject(with: data) as? [String: Any],
              let tag = doc["tag_name"] as? String, let page = (doc["html_url"] as? String).flatMap(URL.init),
              page.absoluteString.hasPrefix(repo + "/"), let files = doc["assets"] as? [[String: Any]] else { throw URLError(.badServerResponse) }
        let version = tag.hasPrefix("v") ? String(tag.dropFirst()) : tag
        guard doc["prerelease"] as? Bool != true, doc["draft"] as? Bool != true,
              version.range(of: #"^[0-9]+(\.[0-9]+)*$"#, options: .regularExpression) != nil else { return Release(version: "0", page: page, file: nil) }
        // a release can be for Windows only
        let name = "DCoTE_Launcher_\(version)_macOS.dmg"
        guard let entry = files.first(where: { $0["name"] as? String == name }) else { return Release(version: "0", page: page, file: nil) }
        return Release(version: version, page: page, file: asset(entry, name: name, tag: tag))
    }

    private static func asset(_ entry: [String: Any], name: String, tag: String) -> Asset? {
        guard let link = entry["browser_download_url"] as? String, link == "\(repo)/releases/download/\(tag)/\(name)",
              let url = URL(string: link), let size = entry["size"] as? Int, size > 0,
              let digest = entry["digest"] as? String, digest.hasPrefix("sha256:") else { return nil }
        let hex = digest.dropFirst(7).lowercased()
        guard hex.count == 64, hex.allSatisfy(\.isHexDigit) else { return nil }
        return Asset(name: name, url: url, sha256: hex, size: size)
    }
}
