import Foundation

actor CopilotProvider: UsageProvider {
    private static let userURL = URL(string: "https://api.github.com/copilot_internal/user")!
    private static let tokenLifetime: TimeInterval = 3600

    private var cachedToken: String?
    private var tokenFoundAt: Date?

    func hasCredentials() async -> Bool {
        (try? token()) != nil
    }

    func fetch() async throws -> ProviderSnapshot {
        let token = try token()
        let request = try HTTP.request(
            Self.userURL,
            headers: [
                "Authorization": "token \(token)",
                "X-GitHub-Api-Version": "2022-11-28"
            ]
        )
        do {
            return CopilotParser.snapshot(try await HTTP.json(for: request), now: Date())
        } catch HTTPError.unauthorized {
            cachedToken = nil
            throw ProviderError.signInExpired
        } catch HTTPError.forbidden {
            throw ProviderError.noSubscription
        } catch HTTPError.status(404) {
            throw ProviderError.noSubscription
        }
    }

    private func token() throws -> String {
        if let cachedToken, let tokenFoundAt, Date().timeIntervalSince(tokenFoundAt) < Self.tokenLifetime {
            return cachedToken
        }
        guard let found = GitHubTokenLocator.find() else {
            cachedToken = nil
            throw ProviderError.notSignedIn
        }
        cachedToken = found
        tokenFoundAt = Date()
        return found
    }
}

enum GitHubTokenLocator {
    private static let ghPaths = ["/opt/homebrew/bin/gh", "/usr/local/bin/gh", "/usr/bin/gh"]

    static func find() -> String? {
        fromCopilotConfig("apps.json") ?? fromCopilotConfig("hosts.json") ?? fromGitHubCLI()
    }

    private static func fromCopilotConfig(_ name: String) -> String? {
        let url = AppInfo.homeDirectory
            .appendingPathComponent(".config/github-copilot", isDirectory: true)
            .appendingPathComponent(name)
        guard let root = JSONTools.readObject(at: url) else { return nil }
        for (key, value) in root.sorted(by: { $0.key < $1.key }) where key.hasPrefix("github.com") {
            if let entry = value as? [String: Any], let token = entry["oauth_token"] as? String, !token.isEmpty {
                return token
            }
        }
        return nil
    }

    private static func fromGitHubCLI() -> String? {
        guard let path = ghPaths.first(where: { FileManager.default.isExecutableFile(atPath: $0) }) else {
            return nil
        }
        let process = Process()
        let output = Pipe()
        process.executableURL = URL(fileURLWithPath: path)
        process.arguments = ["auth", "token", "--hostname", "github.com"]
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        do {
            try process.run()
        } catch {
            return nil
        }
        let deadline = Date().addingTimeInterval(5)
        while process.isRunning && Date() < deadline {
            Thread.sleep(forTimeInterval: 0.05)
        }
        if process.isRunning {
            process.terminate()
            return nil
        }
        guard process.terminationStatus == 0 else { return nil }
        let data = output.fileHandleForReading.readDataToEndOfFile()
        let token = String(decoding: data, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        return token.isEmpty ? nil : token
    }
}

enum CopilotParser {
    static func snapshot(_ json: [String: Any], now: Date) -> ProviderSnapshot {
        let resetDate = JSONTools.date(from: json["quota_reset_date"] ?? json["limited_user_reset_date"])
        var meters: [Meter] = []
        var infoRows: [InfoRow] = []

        let snapshots = json["quota_snapshots"] as? [String: Any] ?? [:]
        let premium = quota(snapshots["premium_interactions"])
        let extras = [("chat", "Chat"), ("completions", "Completions")].compactMap { key, title -> SubMeter? in
            guard let usage = quota(snapshots[key]), !usage.unlimited, let used = usage.utilization else { return nil }
            return SubMeter(id: key, title: title, utilization: used)
        }

        if let premium, premium.unlimited {
            infoRows.append(InfoRow(id: "premium", title: "Premium requests", value: "Unlimited"))
        } else if let premium, let used = premium.utilization {
            meters.append(Meter(
                id: "premium",
                title: "Premium requests",
                utilization: used,
                resetsAt: resetDate,
                caption: "This month",
                subMeters: extras
            ))
        }

        if meters.isEmpty {
            let legacy = legacyMeters(json, resetDate: resetDate)
            if !legacy.isEmpty {
                meters.append(contentsOf: legacy)
            } else if !extras.isEmpty, let first = extras.first {
                meters.append(Meter(
                    id: first.id,
                    title: first.title,
                    utilization: first.utilization,
                    resetsAt: resetDate,
                    caption: "This month",
                    subMeters: Array(extras.dropFirst())
                ))
            }
        }

        return ProviderSnapshot(
            plan: planName(json),
            dateTile: resetDate.map { DateTile(label: "Resets on", date: $0, isEstimate: false) },
            meters: meters,
            infoRows: infoRows,
            offers: OfferScanner.offers(in: [json], now: now),
            fetchedAt: now
        )
    }

    private static func quota(_ value: Any?) -> (unlimited: Bool, utilization: Double?)? {
        guard let dictionary = value as? [String: Any] else { return nil }
        let unlimited = JSONTools.bool(dictionary["unlimited"]) ?? false
        if let percentRemaining = JSONTools.double(dictionary["percent_remaining"]) {
            return (unlimited, min(max(100 - percentRemaining, 0), 100))
        }
        if let entitlement = JSONTools.double(dictionary["entitlement"]), entitlement > 0,
           let remaining = JSONTools.double(dictionary["remaining"]) {
            return (unlimited, min(max((1 - remaining / entitlement) * 100, 0), 100))
        }
        return (unlimited, nil)
    }

    private static func legacyMeters(_ json: [String: Any], resetDate: Date?) -> [Meter] {
        guard
            let monthly = json["monthly_quotas"] as? [String: Any],
            let left = json["limited_user_quotas"] as? [String: Any]
        else { return [] }
        return [("chat", "Chat"), ("completions", "Completions")].compactMap { key, title -> Meter? in
            guard
                let total = JSONTools.double(monthly[key]), total > 0,
                let remaining = JSONTools.double(left[key])
            else { return nil }
            return Meter(
                id: key,
                title: title,
                utilization: min(max((1 - remaining / total) * 100, 0), 100),
                resetsAt: resetDate,
                caption: "This month",
                subMeters: []
            )
        }
    }

    private static func planName(_ json: [String: Any]) -> String? {
        let raw = ((json["copilot_plan"] as? String) ?? "") + " " + ((json["access_type_sku"] as? String) ?? "")
        let lowered = raw.lowercased()
        if lowered.trimmingCharacters(in: .whitespaces).isEmpty { return nil }
        if lowered.contains("enterprise") { return "Enterprise" }
        if lowered.contains("business") { return "Business" }
        if lowered.contains("free") || lowered.contains("limited") { return "Free" }
        if lowered.contains("plus") || lowered.contains("pro_plus") { return "Pro+" }
        if lowered.contains("pro") || lowered.contains("individual") { return "Pro" }
        return Format.words(raw.trimmingCharacters(in: .whitespaces))
    }
}
