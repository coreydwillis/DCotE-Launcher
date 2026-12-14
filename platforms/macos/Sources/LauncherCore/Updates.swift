import Foundation

/// Asks GitHub for the newest release. Nothing is downloaded, and nothing about the player is sent.
public enum Updates {
    private static let latest = URL(string: "https://api.github.com/repos/coreydwillis/DCotE-Launcher/releases/latest")!

    public struct Release: Sendable {
        public let version: String
        public let page: URL
    }

    /// 0.10.0 is newer than 0.9.1
    public static func isNewer(_ a: String, than b: String) -> Bool {
        a.compare(b, options: .numeric) == .orderedDescending
    }

    public static func newest() async throws -> Release {
        var request = URLRequest(url: latest, timeoutInterval: 15)
        request.setValue("DCoTE-Launcher", forHTTPHeaderField: "User-Agent")
        let (data, response) = try await URLSession.shared.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200,
              let doc = try JSONSerialization.jsonObject(with: data) as? [String: Any],
              let tag = doc["tag_name"] as? String, let page = (doc["html_url"] as? String).flatMap(URL.init),
              page.absoluteString.hasPrefix("https://github.com/coreydwillis/DCotE-Launcher/"), let files = doc["assets"] as? [[String: Any]] else { throw URLError(.badServerResponse) }
        // a release can be for Windows only
        guard files.contains(where: { ($0["name"] as? String)?.hasSuffix("_macOS.dmg") == true }) else { return Release(version: "0", page: page) }
        return Release(version: tag.hasPrefix("v") ? String(tag.dropFirst()) : tag, page: page)
    }
}
