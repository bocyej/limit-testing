import Foundation

enum SnapshotParser {
    private static let weeklyModelPrefix = "seven_day_"
    private static let excludedModelKeys: Set<String> = ["oauth_apps"]

    private static let renewalKeys: Set<String> = [
        "current_period_end", "next_billing_date", "next_billing_at", "renews_at",
        "renewal_date", "next_renewal_at", "next_charge_date", "billing_period_end", "period_end"
    ]
    private static let periodStartKeys: Set<String> = [
        "current_period_start", "billing_period_start", "period_start"
    ]
    private static let subscriptionStartKeys: Set<String> = [
        "subscription_created_at", "subscription_started_at", "subscription_start_date"
    ]
    private static let offerKeys: Set<String> = [
        "free_reset", "free_resets", "available_resets", "reset_credits",
        "limit_reset_offer", "limit_reset_offers", "promotion", "promotions",
        "promo", "promos", "offer", "offers"
    ]
    private static let inactiveFlags = ["is_active", "active", "available", "is_available", "eligible", "is_eligible"]
    private static let consumedFlags = ["used", "redeemed", "claimed", "expired"]

    static func snapshot(
        usage: [String: Any],
        profile: [String: Any]?,
        credentials: ClaudeCredentials,
        renewalDayOverride: Int?,
        now: Date = Date(),
        calendar: Calendar = .current
    ) -> UsageSnapshot {
        UsageSnapshot(
            plan: planName(profile: profile, credentials: credentials),
            renewal: renewal(profile: profile, overrideDay: renewalDayOverride, now: now, calendar: calendar),
            session: window(usage["five_hour"]),
            weekly: window(usage["seven_day"]),
            models: models(in: usage),
            offers: offers(in: [usage, profile ?? [:]], now: now),
            fetchedAt: now
        )
    }

    static func window(_ value: Any?) -> UsageWindow? {
        guard
            let dictionary = value as? [String: Any],
            let utilization = JSONTools.double(dictionary["utilization"])
        else { return nil }
        return UsageWindow(utilization: utilization, resetsAt: JSONTools.date(from: dictionary["resets_at"]))
    }

    static func models(in usage: [String: Any]) -> [ModelUsage] {
        usage.compactMap { key, value -> ModelUsage? in
            guard key.hasPrefix(weeklyModelPrefix) else { return nil }
            let suffix = String(key.dropFirst(weeklyModelPrefix.count))
            guard !excludedModelKeys.contains(suffix), let usageWindow = window(value) else { return nil }
            let name = suffix.split(separator: "_").map { $0.capitalized }.joined(separator: " ")
            return ModelUsage(id: key, name: name, window: usageWindow)
        }
        .sorted { $0.name < $1.name }
    }

    static func planName(profile: [String: Any]?, credentials: ClaudeCredentials) -> String {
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
        return type.isEmpty ? "Unknown plan" : type.replacingOccurrences(of: "_", with: " ").capitalized
    }

    static func renewal(profile: [String: Any]?, overrideDay: Int?, now: Date, calendar: Calendar) -> Renewal? {
        if let overrideDay {
            return monthlyRenewal(anchorDay: overrideDay, now: now, calendar: calendar, isEstimate: false)
        }
        guard let profile else { return nil }

        if let end = JSONTools.firstDate(forKeys: renewalKeys, in: profile), end > now {
            let start = JSONTools.firstDate(forKeys: periodStartKeys, in: profile)
                ?? calendar.date(byAdding: .month, value: -1, to: end)
                ?? end
            return Renewal(date: end, periodStart: start, isEstimate: false)
        }

        if let started = JSONTools.firstDate(forKeys: subscriptionStartKeys, in: profile) {
            let anchorDay = calendar.component(.day, from: started)
            return monthlyRenewal(anchorDay: anchorDay, now: now, calendar: calendar, isEstimate: true)
        }
        return nil
    }

    static func monthlyRenewal(anchorDay: Int, now: Date, calendar: Calendar, isEstimate: Bool) -> Renewal? {
        guard let firstOfMonth = calendar.date(from: calendar.dateComponents([.year, .month], from: now)) else {
            return nil
        }
        let today = calendar.startOfDay(for: now)

        func anchorDate(monthOffset: Int) -> Date? {
            guard
                let month = calendar.date(byAdding: .month, value: monthOffset, to: firstOfMonth),
                let length = calendar.range(of: .day, in: .month, for: month)?.count
            else { return nil }
            return calendar.date(byAdding: .day, value: min(anchorDay, length) - 1, to: month)
        }

        guard let thisMonth = anchorDate(monthOffset: 0) else { return nil }
        let renewsThisMonth = thisMonth > today
        guard
            let end = renewsThisMonth ? thisMonth : anchorDate(monthOffset: 1),
            let start = renewsThisMonth ? anchorDate(monthOffset: -1) : thisMonth
        else { return nil }
        return Renewal(date: end, periodStart: start, isEstimate: isEstimate)
    }

    static func offers(in roots: [[String: Any]], now: Date) -> [Offer] {
        var seen = Set<String>()
        var result: [Offer] = []
        for root in roots {
            for match in JSONTools.values(forKeys: offerKeys, in: root) {
                for offer in offers(key: match.key, value: match.value, now: now) where seen.insert(offer.id).inserted {
                    result.append(offer)
                }
            }
        }
        return result
    }

    private static func offers(key: String, value: Any, now: Date) -> [Offer] {
        let isReset = key.lowercased().contains("reset")
        let fallbackTitle = isReset ? "Free reset available" : "Offer available"

        if let array = value as? [Any] {
            return array.enumerated().flatMap { index, element in
                offers(key: "\(key).\(index)", value: element, now: now)
            }
        }

        if let number = value as? NSNumber {
            if JSONTools.isBool(number) {
                return number.boolValue ? [Offer(id: key, title: fallbackTitle, detail: nil, expiresAt: nil)] : []
            }
            let count = number.intValue
            guard count > 0 else { return [] }
            let title = count == 1 ? fallbackTitle : (isReset ? "\(count) free resets available" : "\(count) offers available")
            return [Offer(id: key, title: title, detail: nil, expiresAt: nil)]
        }

        if let dictionary = value as? [String: Any], !dictionary.isEmpty {
            for flag in inactiveFlags {
                if let isOn = dictionary[flag] as? Bool, !isOn { return [] }
            }
            for flag in consumedFlags {
                if let isOn = dictionary[flag] as? Bool, isOn { return [] }
            }
            if let remaining = JSONTools.double(dictionary["remaining"] ?? dictionary["available_count"]), remaining <= 0 {
                return []
            }
            let expiresAt = JSONTools.date(from: dictionary["expires_at"] ?? dictionary["ends_at"] ?? dictionary["valid_until"])
            if let expiresAt, expiresAt < now { return [] }

            let title = JSONTools.string(dictionary, keys: ["title", "headline", "name", "label"]) ?? fallbackTitle
            let detail = JSONTools.string(dictionary, keys: ["description", "message", "body", "subtitle", "details"])
            return [Offer(id: "\(key):\(title)", title: title, detail: detail, expiresAt: expiresAt)]
        }

        if let text = value as? String {
            let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
            return trimmed.isEmpty ? [] : [Offer(id: key, title: fallbackTitle, detail: trimmed, expiresAt: nil)]
        }

        return []
    }
}
