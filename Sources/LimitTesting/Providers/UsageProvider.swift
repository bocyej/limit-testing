import Foundation

protocol UsageProvider: Actor {
    func hasCredentials() async -> Bool
    func fetch() async throws -> ProviderSnapshot
}

enum ProviderError: Error {
    case notSignedIn
    case signInExpired
    case noSubscription
}

enum ProviderMessages {
    static func text(for error: Error, provider: ProviderID) -> String {
        let name = provider.displayName
        switch error {
        case ProviderError.notSignedIn:
            return provider.setupHint
        case ProviderError.signInExpired, HTTPError.unauthorized:
            return provider.expiredHint
        case ProviderError.noSubscription, HTTPError.forbidden:
            return "\(name) isn't active on this account."
        case HTTPError.rateLimited:
            return "\(name) is limiting requests. Trying again in 5 minutes."
        case let urlError as URLError where urlError.code == .notConnectedToInternet:
            return "You're offline. Trying again in 5 minutes."
        case is URLError:
            return "Couldn't reach \(name). Trying again in 5 minutes."
        default:
            return "Couldn't read your \(name) usage. Trying again in 5 minutes."
        }
    }
}

enum RenewalOverride {
    static let key = "renewalDay"

    static var day: Int? {
        let day = UserDefaults.standard.integer(forKey: key)
        return (1...31).contains(day) ? day : nil
    }
}
