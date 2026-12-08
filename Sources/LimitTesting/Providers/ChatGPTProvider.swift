import Foundation

actor ChatGPTProvider: UsageProvider {
    private static let usageURL = URL(string: "https://chatgpt.com/backend-api/wham/usage")!

    private var authFileURL: URL {
        AppInfo.homeDirectory
            .appendingPathComponent(".codex", isDirectory: true)
            .appendingPathComponent("auth.json")
    }

    func hasCredentials() async -> Bool {
        readTokens() != nil
    }

    func fetch() async throws -> ProviderSnapshot {
        guard let tokens = readTokens() else { throw ProviderError.notSignedIn }
        var headers = ["Authorization": "Bearer \(tokens.accessToken)"]
        if let accountID = tokens.accountID {
            headers["ChatGPT-Account-Id"] = accountID
        }
        do {
            let json = try await HTTP.json(for: try HTTP.request(Self.usageURL, headers: headers))
            return ChatGPTParser.snapshot(json, now: Date())
        } catch HTTPError.unauthorized {
            throw ProviderError.signInExpired
        } catch HTTPError.forbidden {
            throw ProviderError.signInExpired
        }
    }

    private func readTokens() -> (accessToken: String, accountID: String?)? {
        guard
            let root = JSONTools.readObject(at: authFileURL),
            let tokens = root["tokens"] as? [String: Any],
            let accessToken = tokens["access_token"] as? String,
            !accessToken.isEmpty
        else { return nil }
        return (accessToken, tokens["account_id"] as? String)
    }
}

enum ChatGPTParser {
    private struct Window {
        let utilization: Double
        let resetsAt: Date?
        let length: Double?
    }

    static func snapshot(_ json: [String: Any], now: Date) -> ProviderSnapshot {
        let rateLimit = json["rate_limit"] as? [String: Any] ?? [:]
        let windows = ["primary_window", "secondary_window"].compactMap { window(rateLimit[$0], now: now) }

        var extras: [SubMeter] = []
        for (index, entry) in ((json["additional_rate_limits"] as? [[String: Any]]) ?? []).enumerated() {
            let name = JSONTools.string(entry, keys: ["limit_name", "metered_feature"]) ?? "Model \(index + 1)"
            let limits = entry["rate_limit"] as? [String: Any] ?? [:]
            if let usageWindow = window(limits["secondary_window"], now: now) ?? window(limits["primary_window"], now: now) {
                extras.append(SubMeter(id: "extra-\(index)", title: Format.words(name), utilization: usageWindow.utilization))
            }
        }
        if let review = json["code_review_rate_limit"] as? [String: Any],
           let usageWindow = window(review["primary_window"], now: now) {
            extras.append(SubMeter(id: "code-review", title: "Code review", utilization: usageWindow.utilization))
        }

        var meters: [Meter] = windows.enumerated().map { index, usageWindow in
            Meter(
                id: "window-\(index)",
                title: title(for: usageWindow, index: index),
                utilization: usageWindow.utilization,
                resetsAt: usageWindow.resetsAt,
                caption: nil,
                subMeters: []
            )
        }
        if !extras.isEmpty, let last = meters.popLast() {
            meters.append(Meter(
                id: last.id,
                title: last.title,
                utilization: last.utilization,
                resetsAt: last.resetsAt,
                caption: last.caption,
                subMeters: extras
            ))
        }

        var offers: [Offer] = []
        if let resets = json["rate_limit_reset_credits"] as? [String: Any],
           let count = JSONTools.double(resets["available_count"]), count >= 1 {
            let whole = Int(count)
            offers.append(Offer(
                id: "banked-resets",
                title: whole == 1 ? "1 banked reset" : "\(whole) banked resets",
                detail: "Redeem it in Codex to clear your current limit.",
                expiresAt: nil
            ))
        }
        offers.append(contentsOf: OfferScanner.offers(in: [json], now: now))

        return ProviderSnapshot(
            plan: (json["plan_type"] as? String).map(planName),
            dateTile: nil,
            meters: meters,
            infoRows: credits(json["credits"]),
            offers: offers,
            fetchedAt: now
        )
    }

    private static func window(_ value: Any?, now: Date) -> Window? {
        guard
            let dictionary = value as? [String: Any],
            let used = JSONTools.double(dictionary["used_percent"])
        else { return nil }
        let resetsAt = JSONTools.date(from: dictionary["reset_at"])
            ?? JSONTools.double(dictionary["reset_after_seconds"]).map { now.addingTimeInterval($0) }
        return Window(utilization: used, resetsAt: resetsAt, length: JSONTools.double(dictionary["limit_window_seconds"]))
    }

    private static func title(for window: Window, index: Int) -> String {
        guard let length = window.length else {
            return index == 0 ? "Current session" : "This week"
        }
        switch Int(length) {
        case 18_000: return "Current session"
        case 86_400: return "Today"
        case 604_800: return "This week"
        default:
            let hours = Int((length / 3600).rounded())
            return hours >= 24 ? "\(hours / 24)-day window" : "\(hours)-hour window"
        }
    }

    private static func credits(_ value: Any?) -> [InfoRow] {
        guard let credits = value as? [String: Any] else { return [] }
        if JSONTools.bool(credits["unlimited"]) == true {
            return [InfoRow(id: "credits", title: "Credits", value: "Unlimited")]
        }
        guard JSONTools.bool(credits["has_credits"]) != false else { return [] }
        if let balance = JSONTools.double(credits["balance"]) {
            return [InfoRow(id: "credits", title: "Credits", value: "\(Format.number(balance)) left")]
        }
        if let text = credits["balance"] as? String, !text.isEmpty {
            return [InfoRow(id: "credits", title: "Credits", value: text)]
        }
        return []
    }

    private static func planName(_ raw: String) -> String {
        switch raw.lowercased() {
        case "free": return "Free"
        case "go": return "Go"
        case "plus": return "Plus"
        case "pro": return "Pro"
        case "team": return "Team"
        case "business": return "Business"
        case "enterprise": return "Enterprise"
        case "edu": return "Edu"
        default: return Format.words(raw)
        }
    }
}
