import AppKit
import Observation

@MainActor
@Observable
final class UsageStore {
    enum Status: Equatable {
        case idle
        case loading
        case failed(String)
    }

    static let renewalDayKey = "renewalDay"

    private static let refreshInterval: Duration = .seconds(300)
    private static let wakeDelay: Duration = .seconds(5)
    private static let staleInterval: TimeInterval = 60
    private static let profileLifetime: TimeInterval = 6 * 3600

    private(set) var snapshot: UsageSnapshot?
    private(set) var status: Status = .idle
    private(set) var needsSignIn = false

    @ObservationIgnored private var credentials: ClaudeCredentials?
    @ObservationIgnored private var cachedProfile: (data: Data, fetchedAt: Date)?
    @ObservationIgnored private var pollTask: Task<Void, Never>?
    @ObservationIgnored private var workspaceObservers: [NSObjectProtocol] = []
    @ObservationIgnored private let client = UsageClient(userAgent: "LimitTesting/\(AppInfo.version)")

    var errorMessage: String? {
        if case .failed(let message) = status { return message }
        return nil
    }

    init() {
        observeSleepAndWake()
        startPolling(after: .zero)
    }

    func refreshIfStale() {
        guard status != .loading else { return }
        if let fetchedAt = snapshot?.fetchedAt, Date().timeIntervalSince(fetchedAt) < Self.staleInterval {
            return
        }
        Task { await refresh() }
    }

    func refresh() async {
        guard status != .loading else { return }
        status = .loading
        do {
            let credentials = try await loadCredentials()
            let profileData = await currentProfile(token: credentials.accessToken)
            let usageData = try await client.fetch("usage", token: credentials.accessToken)
            let usage = try JSONTools.object(from: usageData)
            let profile = profileData.flatMap { try? JSONTools.object(from: $0) }
            snapshot = SnapshotParser.snapshot(
                usage: usage,
                profile: profile,
                credentials: credentials,
                renewalDayOverride: renewalDayOverride
            )
            needsSignIn = false
            status = .idle
        } catch {
            handle(error)
        }
    }

    private var renewalDayOverride: Int? {
        let day = UserDefaults.standard.integer(forKey: Self.renewalDayKey)
        return (1...31).contains(day) ? day : nil
    }

    private func loadCredentials() async throws -> ClaudeCredentials {
        if let credentials, !credentials.isExpired {
            return credentials
        }
        let loaded = try await Task.detached(priority: .utility) {
            try CredentialsProvider.load()
        }.value
        guard !loaded.isExpired else { throw CredentialsError.expired }
        credentials = loaded
        return loaded
    }

    private func currentProfile(token: String) async -> Data? {
        if let cachedProfile, Date().timeIntervalSince(cachedProfile.fetchedAt) < Self.profileLifetime {
            return cachedProfile.data
        }
        guard let data = try? await client.fetch("profile", token: token) else {
            return cachedProfile?.data
        }
        cachedProfile = (data, Date())
        return data
    }

    private func handle(_ error: Error) {
        switch error {
        case CredentialsError.notFound:
            needsSignIn = true
            status = .failed("Sign in to Claude Code to see your usage.")
        case CredentialsError.expired, UsageClientError.unauthorized:
            credentials = nil
            status = .failed("Your Claude Code sign-in expired. Run claude in Terminal to renew it.")
        case UsageClientError.http(429):
            status = .failed("Claude is limiting requests. Trying again in 5 minutes.")
        case let urlError as URLError where urlError.code == .notConnectedToInternet:
            status = .failed("You're offline. Trying again in 5 minutes.")
        case is URLError:
            status = .failed("Couldn't reach Claude. Trying again in 5 minutes.")
        default:
            status = .failed("Couldn't read your usage. Trying again in 5 minutes.")
        }
    }

    private func startPolling(after delay: Duration) {
        pollTask?.cancel()
        pollTask = Task { [weak self] in
            try? await Task.sleep(for: delay)
            while !Task.isCancelled {
                await self?.refresh()
                try? await Task.sleep(for: Self.refreshInterval)
            }
        }
    }

    private func stopPolling() {
        pollTask?.cancel()
        pollTask = nil
    }

    private func observeSleepAndWake() {
        let center = NSWorkspace.shared.notificationCenter
        workspaceObservers.append(
            center.addObserver(forName: NSWorkspace.willSleepNotification, object: nil, queue: .main) { [weak self] _ in
                MainActor.assumeIsolated { self?.stopPolling() }
            }
        )
        workspaceObservers.append(
            center.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) { [weak self] _ in
                MainActor.assumeIsolated { self?.startPolling(after: Self.wakeDelay) }
            }
        )
    }
}
