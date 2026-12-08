import Foundation

struct SubMeter: Identifiable, Equatable {
    let id: String
    let title: String
    let utilization: Double

    var fraction: Double {
        min(max(utilization / 100, 0), 1)
    }
}

struct Meter: Identifiable, Equatable {
    let id: String
    let title: String
    let utilization: Double
    let resetsAt: Date?
    let caption: String?
    let subMeters: [SubMeter]

    var fraction: Double {
        min(max(utilization / 100, 0), 1)
    }
}

struct InfoRow: Identifiable, Equatable {
    let id: String
    let title: String
    let value: String
}

struct DateTile: Equatable {
    let label: String
    let date: Date
    let isEstimate: Bool
}

struct Offer: Identifiable, Equatable {
    let id: String
    let title: String
    let detail: String?
    let expiresAt: Date?
}

struct ProviderSnapshot: Equatable {
    let plan: String?
    let dateTile: DateTile?
    let meters: [Meter]
    let infoRows: [InfoRow]
    let offers: [Offer]
    let fetchedAt: Date

    var reportsUsage: Bool {
        !meters.isEmpty || !infoRows.isEmpty
    }
}

struct ProviderState {
    var snapshot: ProviderSnapshot?
    var isLoading = false
    var errorMessage: String?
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
