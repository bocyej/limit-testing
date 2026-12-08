import Foundation

enum JSONTools {
    private static let fractionalFormatter: ISO8601DateFormatter = {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        return formatter
    }()

    private static let plainFormatter: ISO8601DateFormatter = {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withInternetDateTime]
        return formatter
    }()

    private static let dateOnlyFormatter: ISO8601DateFormatter = {
        let formatter = ISO8601DateFormatter()
        formatter.formatOptions = [.withFullDate]
        return formatter
    }()

    static func object(from data: Data) throws -> [String: Any] {
        guard let object = try JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            throw HTTPError.invalidResponse
        }
        return object
    }

    static func readObject(at url: URL) -> [String: Any]? {
        guard let data = try? Data(contentsOf: url) else { return nil }
        return try? object(from: data)
    }

    static func date(from value: Any?) -> Date? {
        if let string = value as? String {
            return parseISO(string)
        }
        if let number = value as? NSNumber, !isBool(number) {
            let raw = number.doubleValue
            guard raw > 0 else { return nil }
            return Date(timeIntervalSince1970: raw > 10_000_000_000 ? raw / 1000 : raw)
        }
        return nil
    }

    static func double(_ value: Any?) -> Double? {
        if let number = value as? NSNumber, !isBool(number) {
            return number.doubleValue
        }
        if let string = value as? String {
            return Double(string)
        }
        return nil
    }

    static func bool(_ value: Any?) -> Bool? {
        if let number = value as? NSNumber, isBool(number) {
            return number.boolValue
        }
        return nil
    }

    static func string(_ dictionary: [String: Any], keys: [String]) -> String? {
        for key in keys {
            if let value = dictionary[key] as? String {
                let trimmed = value.trimmingCharacters(in: .whitespacesAndNewlines)
                if !trimmed.isEmpty { return trimmed }
            }
        }
        return nil
    }

    static func isBool(_ number: NSNumber) -> Bool {
        CFGetTypeID(number) == CFBooleanGetTypeID()
    }

    static func values(forKeys keys: Set<String>, in value: Any) -> [(key: String, value: Any)] {
        var found: [(key: String, value: Any)] = []
        if let dictionary = value as? [String: Any] {
            for (key, child) in dictionary.sorted(by: { $0.key < $1.key }) {
                if keys.contains(key.lowercased()) {
                    found.append((key, child))
                } else {
                    found.append(contentsOf: values(forKeys: keys, in: child))
                }
            }
        } else if let array = value as? [Any] {
            for child in array {
                found.append(contentsOf: values(forKeys: keys, in: child))
            }
        }
        return found
    }

    static func firstDate(forKeys keys: Set<String>, in value: Any) -> Date? {
        for match in values(forKeys: keys, in: value) {
            if let found = date(from: match.value) { return found }
        }
        return nil
    }

    private static func parseISO(_ string: String) -> Date? {
        if let parsed = fractionalFormatter.date(from: string) ?? plainFormatter.date(from: string) {
            return parsed
        }
        let withoutFraction = string.replacingOccurrences(of: #"\.\d+"#, with: "", options: .regularExpression)
        return plainFormatter.date(from: withoutFraction) ?? dateOnlyFormatter.date(from: string)
    }
}
