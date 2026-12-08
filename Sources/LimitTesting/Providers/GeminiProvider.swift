import Foundation

actor GeminiProvider: UsageProvider {
    private struct StoredCredentials {
        let accessToken: String
        let refreshToken: String?
        let expiresAt: Date?
    }

    private struct ProjectInfo {
        let projectID: String?
        let tier: String?
        let fetchedAt: Date
    }

    private static let codeAssistBase = "https://cloudcode-pa.googleapis.com/v1internal:"
    private static let tokenURL = URL(string: "https://oauth2.googleapis.com/token")!
    private static let projectLifetime: TimeInterval = 6 * 3600
    private static let unsupportedAuthTypes: Set<String> = ["gemini-api-key", "vertex-ai", "cloud-shell", "compute-default-credentials"]

    private var refreshed: (token: String, expiresAt: Date)?
    private var projectInfo: ProjectInfo?
    private var oauthClient: GeminiCLILocator.OAuthClient?
    private var searchedForClient = false

    private var geminiDirectory: URL {
        AppInfo.homeDirectory.appendingPathComponent(".gemini", isDirectory: true)
    }

    func hasCredentials() async -> Bool {
        guard readCredentials() != nil else { return false }
        return !Self.unsupportedAuthTypes.contains(selectedAuthType() ?? "")
    }

    func fetch() async throws -> ProviderSnapshot {
        let token = try await accessToken()
        do {
            let info = try await currentProjectInfo(token: token)
            var body: [String: Any] = [:]
            if let projectID = info.projectID {
                body["project"] = projectID
            }
            let quota = try await call("retrieveUserQuota", token: token, body: body)
            return GeminiParser.snapshot(quota: quota, tier: info.tier, now: Date())
        } catch HTTPError.unauthorized {
            refreshed = nil
            throw ProviderError.signInExpired
        }
    }

    private func readCredentials() -> StoredCredentials? {
        guard
            let root = JSONTools.readObject(at: geminiDirectory.appendingPathComponent("oauth_creds.json")),
            let accessToken = root["access_token"] as? String,
            !accessToken.isEmpty
        else { return nil }
        return StoredCredentials(
            accessToken: accessToken,
            refreshToken: root["refresh_token"] as? String,
            expiresAt: JSONTools.date(from: root["expiry_date"])
        )
    }

    private func selectedAuthType() -> String? {
        guard let settings = JSONTools.readObject(at: geminiDirectory.appendingPathComponent("settings.json")) else {
            return nil
        }
        if let value = settings["selectedAuthType"] as? String {
            return value
        }
        let security = settings["security"] as? [String: Any]
        let auth = security?["auth"] as? [String: Any]
        return auth?["selectedType"] as? String
    }

    private func accessToken() async throws -> String {
        guard let stored = readCredentials() else { throw ProviderError.notSignedIn }
        let soon = Date().addingTimeInterval(60)
        guard let expiresAt = stored.expiresAt, expiresAt <= soon else {
            return stored.accessToken
        }
        if let refreshed, refreshed.expiresAt > soon {
            return refreshed.token
        }
        guard let refreshToken = stored.refreshToken, let client = locateClient() else {
            throw ProviderError.signInExpired
        }
        do {
            let request = try HTTP.request(
                Self.tokenURL,
                method: "POST",
                formBody: [
                    "client_id": client.id,
                    "client_secret": client.secret,
                    "refresh_token": refreshToken,
                    "grant_type": "refresh_token"
                ]
            )
            let json = try await HTTP.json(for: request)
            guard let token = json["access_token"] as? String else { throw ProviderError.signInExpired }
            let lifetime = JSONTools.double(json["expires_in"]) ?? 3000
            refreshed = (token, Date().addingTimeInterval(lifetime))
            return token
        } catch is HTTPError {
            throw ProviderError.signInExpired
        }
    }

    private func locateClient() -> GeminiCLILocator.OAuthClient? {
        if !searchedForClient {
            oauthClient = GeminiCLILocator.findOAuthClient()
            searchedForClient = oauthClient != nil
        }
        return oauthClient
    }

    private func currentProjectInfo(token: String) async throws -> ProjectInfo {
        if let projectInfo, Date().timeIntervalSince(projectInfo.fetchedAt) < Self.projectLifetime {
            return projectInfo
        }
        let body: [String: Any] = [
            "metadata": [
                "ideType": "IDE_UNSPECIFIED",
                "platform": "PLATFORM_UNSPECIFIED",
                "pluginType": "GEMINI"
            ]
        ]
        let json = try await call("loadCodeAssist", token: token, body: body)
        let info = ProjectInfo(
            projectID: projectID(from: json["cloudaicompanionProject"]),
            tier: GeminiParser.tierName(from: json),
            fetchedAt: Date()
        )
        projectInfo = info
        return info
    }

    private func projectID(from value: Any?) -> String? {
        if let text = value as? String, !text.isEmpty { return text }
        if let dictionary = value as? [String: Any] { return dictionary["id"] as? String }
        return nil
    }

    private func call(_ method: String, token: String, body: [String: Any]) async throws -> [String: Any] {
        guard let url = URL(string: Self.codeAssistBase + method) else { throw HTTPError.invalidResponse }
        let request = try HTTP.request(url, method: "POST", headers: ["Authorization": "Bearer \(token)"], jsonBody: body)
        return try await HTTP.json(for: request)
    }
}

enum GeminiParser {
    static func snapshot(quota: [String: Any], tier: String?, now: Date) -> ProviderSnapshot {
        var models: [String: (remaining: Double, resetsAt: Date?)] = [:]
        for bucket in (quota["buckets"] as? [[String: Any]]) ?? [] {
            guard
                let modelID = bucket["modelId"] as? String,
                let remaining = JSONTools.double(bucket["remainingFraction"])
            else { continue }
            let key = modelID.split(separator: "_").first.map(String.init) ?? modelID
            let resetsAt = JSONTools.date(from: bucket["resetTime"])
            if let existing = models[key] {
                models[key] = (min(existing.remaining, remaining), earliest(existing.resetsAt, resetsAt))
            } else {
                models[key] = (remaining, resetsAt)
            }
        }

        let subMeters = models
            .map { key, value in
                SubMeter(id: key, title: Format.words(key), utilization: (1 - min(max(value.remaining, 0), 1)) * 100)
            }
            .sorted { $0.title < $1.title }

        var meters: [Meter] = []
        if let highest = subMeters.map(\.utilization).max() {
            let resetsAt = models.values.compactMap { $0.resetsAt }.min()
            meters.append(Meter(
                id: "today",
                title: "Today",
                utilization: highest,
                resetsAt: resetsAt,
                caption: nil,
                subMeters: subMeters
            ))
        }

        return ProviderSnapshot(
            plan: tier,
            dateTile: nil,
            meters: meters,
            infoRows: [],
            offers: OfferScanner.offers(in: [quota], now: now),
            fetchedAt: now
        )
    }

    static func tierName(from json: [String: Any]) -> String? {
        if let paid = json["paidTier"] as? [String: Any], let name = JSONTools.string(paid, keys: ["name"]) {
            return name
        }
        guard let current = json["currentTier"] as? [String: Any] else { return nil }
        switch current["id"] as? String {
        case "free-tier": return "Free"
        case "standard-tier": return "Standard"
        case "legacy-tier": return "Legacy"
        default: return JSONTools.string(current, keys: ["name", "id"]).map(Format.words)
        }
    }

    private static func earliest(_ first: Date?, _ second: Date?) -> Date? {
        switch (first, second) {
        case let (lhs?, rhs?): return min(lhs, rhs)
        case let (lhs?, nil): return lhs
        case let (nil, rhs?): return rhs
        default: return nil
        }
    }
}

enum GeminiCLILocator {
    struct OAuthClient {
        let id: String
        let secret: String
    }

    private static let corePath = "@google/gemini-cli-core/dist/src/code_assist/oauth2.js"

    static func findOAuthClient() -> OAuthClient? {
        for entry in candidateFiles() {
            if let client = extractClient(from: entry) {
                return client
            }
        }
        return nil
    }

    private static func binaryCandidates() -> [URL] {
        let home = AppInfo.homeDirectory.path
        var paths = [
            "/opt/homebrew/bin/gemini",
            "/usr/local/bin/gemini",
            "\(home)/.npm-global/bin/gemini",
            "\(home)/.bun/bin/gemini",
            "\(home)/.volta/bin/gemini",
            "\(home)/.local/bin/gemini"
        ]
        let nvm = URL(fileURLWithPath: "\(home)/.nvm/versions/node", isDirectory: true)
        if let versions = try? FileManager.default.contentsOfDirectory(atPath: nvm.path) {
            paths.append(contentsOf: versions.map { "\(nvm.path)/\($0)/bin/gemini" })
        }
        return paths
            .filter { FileManager.default.fileExists(atPath: $0) }
            .map { URL(fileURLWithPath: $0).resolvingSymlinksInPath() }
    }

    private static func candidateFiles() -> [URL] {
        var files: [URL] = []
        for binary in binaryCandidates() {
            files.append(binary)
            var directory = binary.deletingLastPathComponent()
            for _ in 0..<8 {
                files.append(directory.appendingPathComponent("node_modules/\(corePath)"))
                files.append(directory.appendingPathComponent(corePath))
                if directory.lastPathComponent == "node_modules" {
                    files.append(directory.appendingPathComponent(corePath))
                }
                directory.deleteLastPathComponent()
            }
        }
        var seen = Set<String>()
        return files.filter { FileManager.default.fileExists(atPath: $0.path) && seen.insert($0.path).inserted }
    }

    private static func extractClient(from file: URL) -> OAuthClient? {
        guard
            let attributes = try? FileManager.default.attributesOfItem(atPath: file.path),
            let size = attributes[.size] as? NSNumber,
            size.intValue < 40_000_000,
            let text = try? String(contentsOf: file, encoding: .utf8),
            let id = firstMatch(#"OAUTH_CLIENT_ID\s*=\s*['"]([^'"]+)['"]"#, in: text),
            let secret = firstMatch(#"OAUTH_CLIENT_SECRET\s*=\s*['"]([^'"]+)['"]"#, in: text)
        else { return nil }
        return OAuthClient(id: id, secret: secret)
    }

    private static func firstMatch(_ pattern: String, in text: String) -> String? {
        guard
            let regex = try? NSRegularExpression(pattern: pattern),
            let match = regex.firstMatch(in: text, range: NSRange(text.startIndex..., in: text)),
            match.numberOfRanges > 1,
            let range = Range(match.range(at: 1), in: text)
        else { return nil }
        return String(text[range])
    }
}
