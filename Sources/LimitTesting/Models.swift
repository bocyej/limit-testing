import Foundation

struct UsageWindow: Equatable {
    let utilization: Double
    let resetsAt: Date?

    var fraction: Double {
        min(max(utilization / 100, 0), 1)
    }
}

struct ModelUsage: Identifiable, Equatable {
    let id: String
    let name: String
    let window: UsageWindow
}

struct Renewal: Equatable {
    let date: Date
    let periodStart: Date
    let isEstimate: Bool
}

struct Offer: Identifiable, Equatable {
    let id: String
    let title: String
    let detail: String?
    let expiresAt: Date?
}

struct UsageSnapshot: Equatable {
    let plan: String
    let renewal: Renewal?
    let session: UsageWindow?
    let weekly: UsageWindow?
    let models: [ModelUsage]
    let offers: [Offer]
    let fetchedAt: Date
}

enum UsageLevel {
    case normal
    case high
    case critical

    init(utilization: Double) {
        if utilization >= 95 {
            self = .critical
        } else if utilization >= 80 {
            self = .high
        } else {
            self = .normal
        }
    }
}
