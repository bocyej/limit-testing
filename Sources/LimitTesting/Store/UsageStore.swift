import AppKit
import Observation

@MainActor
@Observable
final class UsageStore {
    private static let selectedKey = "selectedProvider"
    private static let refreshInterval: Duration = .seconds(300)
    private static let wakeDelay: Duration = .seconds(5)
    private static let staleInterval: TimeInterval = 60

    private(set) var available: [ProviderID] = []
    private(set) var states: [ProviderID: ProviderState] = [:]
    private(set) var selected: ProviderID?
    private(set) var hasDetected = false
    private(set) var isDetecting = false

    private let providers: [ProviderID: any UsageProvider] = [
        .claude: ClaudeProvider(),
        .chatgpt: ChatGPTProvider(),
        .gemini: GeminiProvider(),
        .copilot: CopilotProvider()
    ]
    @ObservationIgnored private var pollTask: Task<Void, Never>?
    @ObservationIgnored private var workspaceObservers: [NSObjectProtocol] = []

    init() {
        observeSleepAndWake()
        startPolling(after: .zero)
    }

    func state(for provider: ProviderID) -> ProviderState {
        states[provider] ?? ProviderState()
    }

    func select(_ provider: ProviderID) {
        selected = provider
        UserDefaults.standard.set(provider.rawValue, forKey: Self.selectedKey)
        refreshIfStale(provider)
    }

    func popoverOpened() {
        if let selected {
            refreshIfStale(selected)
        } else if !isDetecting {
            Task { await refreshAll() }
        }
    }

    func refreshIfStale(_ provider: ProviderID) {
        let current = state(for: provider)
        guard !current.isLoading else { return }
        if let fetchedAt = current.snapshot?.fetchedAt, Date().timeIntervalSince(fetchedAt) < Self.staleInterval {
            return
        }
        Task { await refresh(provider) }
    }

    func refreshAll() async {
        await detect()
        await withTaskGroup(of: Void.self) { group in
            for provider in available {
                group.addTask { await self.refresh(provider) }
            }
        }
    }

    func refresh(_ provider: ProviderID) async {
        guard let source = providers[provider], !state(for: provider).isLoading else { return }
        update(provider) { $0.isLoading = true }
        do {
            let snapshot = try await source.fetch()
            update(provider) {
                $0.snapshot = snapshot
                $0.errorMessage = nil
                $0.isLoading = false
            }
        } catch {
            let message = ProviderMessages.text(for: error, provider: provider)
            update(provider) {
                $0.errorMessage = message
                $0.isLoading = false
            }
        }
    }

    private func detect() async {
        guard !isDetecting else { return }
        isDetecting = true
        var found: [ProviderID] = []
        for provider in ProviderID.allCases {
            if let source = providers[provider], await source.hasCredentials() {
                found.append(provider)
            }
        }
        available = found
        for provider in Array(states.keys) where !found.contains(provider) {
            states[provider] = nil
        }
        if let selected, found.contains(selected) {
            isDetecting = false
            hasDetected = true
            return
        }
        let stored = UserDefaults.standard.string(forKey: Self.selectedKey).flatMap(ProviderID.init(rawValue:))
        selected = stored.flatMap { found.contains($0) ? $0 : nil } ?? found.first
        isDetecting = false
        hasDetected = true
    }

    private func update(_ provider: ProviderID, _ change: (inout ProviderState) -> Void) {
        var state = states[provider] ?? ProviderState()
        change(&state)
        states[provider] = state
    }

    private func startPolling(after delay: Duration) {
        pollTask?.cancel()
        pollTask = Task { [weak self] in
            try? await Task.sleep(for: delay)
            while !Task.isCancelled {
                await self?.refreshAll()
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
