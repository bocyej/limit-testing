import Foundation

enum OfferScanner {
    private static let offerKeys: Set<String> = [
        "free_reset", "free_resets", "available_resets", "reset_credits",
        "limit_reset_offer", "limit_reset_offers", "promotion", "promotions",
        "promo", "promos", "offer", "offers"
    ]
    private static let inactiveFlags = ["is_active", "active", "available", "is_available", "eligible", "is_eligible"]
    private static let consumedFlags = ["used", "redeemed", "claimed", "expired"]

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
            for flag in inactiveFlags where JSONTools.bool(dictionary[flag]) == false {
                return []
            }
            for flag in consumedFlags where JSONTools.bool(dictionary[flag]) == true {
                return []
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
