import Foundation
import Security

struct ClaudeCredentials {
    let accessToken: String
    let expiresAt: Date?
    let subscriptionType: String?
    let rateLimitTier: String?

    var isExpired: Bool {
        guard let expiresAt else { return false }
        return expiresAt <= Date().addingTimeInterval(30)
    }
}

enum ClaudeCredentialsStore {
    static let keychainService = "Claude Code-credentials"

    private static var fileURL: URL {
        AppInfo.homeDirectory
            .appendingPathComponent(".claude", isDirectory: true)
            .appendingPathComponent(".credentials.json")
    }

    static func exists() -> Bool {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: keychainService,
            kSecReturnAttributes as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        if SecItemCopyMatching(query as CFDictionary, nil) == errSecSuccess {
            return true
        }
        return FileManager.default.fileExists(atPath: fileURL.path)
    }

    static func load() throws -> ClaudeCredentials {
        if let data = keychainData(), let credentials = parse(data) {
            return credentials
        }
        if let data = try? Data(contentsOf: fileURL), let credentials = parse(data) {
            return credentials
        }
        throw ProviderError.notSignedIn
    }

    private static func keychainData() -> Data? {
        let process = Process()
        process.executableURL = URL(fileURLWithPath: "/usr/bin/security")
        process.arguments = ["find-generic-password", "-s", keychainService, "-w"]
        let output = Pipe()
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        do {
            try process.run()
        } catch {
            return nil
        }
        let data = output.fileHandleForReading.readDataToEndOfFile()
        process.waitUntilExit()
        guard process.terminationStatus == 0 else { return nil }
        let text = String(decoding: data, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        return text.isEmpty ? nil : Data(text.utf8)
    }

    private static func parse(_ data: Data) -> ClaudeCredentials? {
        guard
            let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
            let oauth = root["claudeAiOauth"] as? [String: Any],
            let token = oauth["accessToken"] as? String,
            !token.isEmpty
        else { return nil }
        return ClaudeCredentials(
            accessToken: token,
            expiresAt: JSONTools.date(from: oauth["expiresAt"]),
            subscriptionType: oauth["subscriptionType"] as? String,
            rateLimitTier: oauth["rateLimitTier"] as? String
        )
    }
}

actor ClaudeProvider: UsageProvider {
    private static let baseURL = URL(string: "https://api.anthropic.com/api/oauth/")!
    private static let betaHeader = "oauth-2025-04-20"
    private static let profileLifetime: TimeInterval = 6 * 3600

    private var credentials: ClaudeCredentials?
    private var cachedProfile: [String: Any]?
    private var profileFetchedAt: Date?

    func hasCredentials() async -> Bool {
        ClaudeCredentialsStore.exists()
    }

    func fetch() async throws -> ProviderSnapshot {
        let credentials = try currentCredentials()
        let profile = await currentProfile(token: credentials.accessToken)
        let usage: [String: Any]
        do {
            usage = try await HTTP.json(for: try request("usage", token: credentials.accessToken))
        } catch HTTPError.unauthorized {
            self.credentials = nil
            throw ProviderError.signInExpired
        } catch HTTPError.forbidden {
            self.credentials = nil
            throw ProviderError.signInExpired
        }
        return ClaudeParser.snapshot(
            usage: usage,
            profile: profile,
            credentials: credentials,
            renewalDayOverride: RenewalOverride.day
        )
    }

    private func currentCredentials() throws -> ClaudeCredentials {
        if let credentials, !credentials.isExpired {
            return credentials
        }
        let loaded = try ClaudeCredentialsStore.load()
        guard !loaded.isExpired else { throw ProviderError.signInExpired }
        credentials = loaded
        return loaded
    }

    private func currentProfile(token: String) async -> [String: Any]? {
        if let cachedProfile, let profileFetchedAt, Date().timeIntervalSince(profileFetchedAt) < Self.profileLifetime {
            return cachedProfile
        }
        guard let fresh = try? await HTTP.json(for: try request("profile", token: token)) else {
            return cachedProfile
        }
        cachedProfile = fresh
        profileFetchedAt = Date()
        return fresh
    }

    private func request(_ path: String, token: String) throws -> URLRequest {
        try HTTP.request(
            Self.baseURL.appendingPathComponent(path),
            headers: [
                "Authorization": "Bearer \(token)",
                "anthropic-beta": Self.betaHeader
            ]
        )
    }
}

enum ClaudeParser {
    private static let weeklyModelPrefix = "seven_day_"
    private static let excludedModelKeys: Set<String> = ["oauth_apps"]
    private static let renewalKeys: Set<String> = [
        "current_period_end", "next_billing_date", "next_billing_at", "renews_at",
        "renewal_date", "next_renewal_at", "next_charge_date", "billing_period_end", "period_end"
    ]
    private static let subscriptionStartKeys: Set<String> = [
        "subscription_created_at", "subscription_started_at", "subscription_start_date"
    ]

    static func snapshot(
        usage: [String: Any],
        profile: [String: Any]?,
        credentials: ClaudeCredentials,
        renewalDayOverride: Int?,
        now: Date = Date(),
        calendar: Calendar = .current
    ) -> ProviderSnapshot {
        var meters: [Meter] = []
        if let session = window(usage["five_hour"]) {
            meters.append(Meter(
                id: "session",
                title: "Current session",
                utilization: session.utilization,
                resetsAt: session.resetsAt,
                caption: session.resetsAt == nil ? "Starts with your next message" : nil,
                subMeters: []
            ))
        }
        if let weekly = window(usage["seven_day"]) {
            meters.append(Meter(
                id: "week",
                title: "This week",
                utilization: weekly.utilization,
                resetsAt: weekly.resetsAt,
                caption: nil,
                subMeters: modelMeters(in: usage)
            ))
        }
        let renewal = renewalDate(profile: profile, overrideDay: renewalDayOverride, now: now, calendar: calendar)
        return ProviderSnapshot(
            plan: planName(profile: profile, credentials: credentials),
            dateTile: renewal.map { DateTile(label: "Renews on", date: $0.date, isEstimate: $0.isEstimate) },
            meters: meters,
            infoRows: [],
            fetchedAt: now
        )
    }

    private static func window(_ value: Any?) -> (utilization: Double, resetsAt: Date?)? {
        guard
            let dictionary = value as? [String: Any],
            let utilization = JSONTools.double(dictionary["utilization"])
        else { return nil }
        return (utilization, JSONTools.date(from: dictionary["resets_at"]))
    }

    private static func modelMeters(in usage: [String: Any]) -> [SubMeter] {
        usage.compactMap { key, value -> SubMeter? in
            guard key.hasPrefix(weeklyModelPrefix) else { return nil }
            let suffix = String(key.dropFirst(weeklyModelPrefix.count))
            guard !excludedModelKeys.contains(suffix), let usageWindow = window(value) else { return nil }
            return SubMeter(id: key, title: Format.words(suffix), utilization: usageWindow.utilization)
        }
        .sorted { $0.title < $1.title }
    }

    private static func planName(profile: [String: Any]?, credentials: ClaudeCredentials) -> String {
        let organization = profile?["organization"] as? [String: Any]
        let tier = ((organization?["rate_limit_tier"] as? String) ?? credentials.rateLimitTier ?? "").lowercased()
        let type = ((organization?["organization_type"] as? String) ?? credentials.subscriptionType ?? "").lowercased()

        if tier.contains("20x") { return "Max 20x" }
        if tier.contains("5x") { return "Max 5x" }

        let combined = "\(type) \(tier)"
        let names: [(needle: String, name: String)] = [
            ("enterprise", "Enterprise"), ("team", "Team"), ("max", "Max"), ("pro", "Pro"), ("free", "Free")
        ]
        for entry in names where combined.contains(entry.needle) {
            return entry.name
        }
        return type.isEmpty ? "Unknown plan" : Format.words(type)
    }

    private static func renewalDate(profile: [String: Any]?, overrideDay: Int?, now: Date, calendar: Calendar) -> (date: Date, isEstimate: Bool)? {
        if let overrideDay, let date = nextMonthly(anchorDay: overrideDay, now: now, calendar: calendar) {
            return (date, false)
        }
        guard let profile else { return nil }
        if let end = JSONTools.firstDate(forKeys: renewalKeys, in: profile), end > now {
            return (end, false)
        }
        if let started = JSONTools.firstDate(forKeys: subscriptionStartKeys, in: profile),
           let date = nextMonthly(anchorDay: calendar.component(.day, from: started), now: now, calendar: calendar) {
            return (date, true)
        }
        return nil
    }

    private static func nextMonthly(anchorDay: Int, now: Date, calendar: Calendar) -> Date? {
        guard let firstOfMonth = calendar.date(from: calendar.dateComponents([.year, .month], from: now)) else {
            return nil
        }
        let today = calendar.startOfDay(for: now)
        for offset in 0...1 {
            guard
                let month = calendar.date(byAdding: .month, value: offset, to: firstOfMonth),
                let length = calendar.range(of: .day, in: .month, for: month)?.count,
                let candidate = calendar.date(byAdding: .day, value: min(anchorDay, length) - 1, to: month)
            else { continue }
            if candidate > today { return candidate }
        }
        return nil
    }
}
