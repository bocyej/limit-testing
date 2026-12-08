import AppKit
import SwiftUI

struct PopoverView: View {
    let store: UsageStore

    var body: some View {
        TimelineView(.periodic(from: .now, by: 30)) { context in
            VStack(spacing: 6) {
                if let selected = store.selected {
                    if store.available.count > 1 {
                        ProviderTabBar(providers: store.available, selected: selected) { store.select($0) }
                    }
                    ProviderPanel(
                        provider: selected,
                        state: store.state(for: selected),
                        now: context.date,
                        onRefresh: { Task { await store.refresh(selected) } }
                    )
                } else if store.hasDetected {
                    NoProvidersView(isChecking: store.isDetecting) {
                        Task { await store.refreshAll() }
                    }
                } else {
                    LoadingTile(text: "Looking for your AI tools…")
                }
                ActionsRow(provider: store.selected)
                FooterRow(message: footerMessage)
            }
            .padding(12)
        }
        .frame(width: 340)
        .background(Theme.background)
        .environment(\.colorScheme, .dark)
        .onAppear { store.popoverOpened() }
    }

    private var footerMessage: String {
        guard let selected = store.selected else { return "" }
        let state = store.state(for: selected)
        guard state.snapshot != nil, let message = state.errorMessage else { return "" }
        return message
    }
}

private struct ProviderTabBar: View {
    let providers: [ProviderID]
    let selected: ProviderID
    let onSelect: (ProviderID) -> Void

    var body: some View {
        HStack(spacing: 4) {
            ForEach(Array(providers.enumerated()), id: \.element) { index, provider in
                let isSelected = provider == selected
                Button {
                    onSelect(provider)
                } label: {
                    Text(provider.displayName)
                        .font(.system(size: 11, weight: .semibold))
                        .tracking(0.6)
                        .textCase(.uppercase)
                        .lineLimit(1)
                        .minimumScaleFactor(0.8)
                        .frame(maxWidth: .infinity, minHeight: 32)
                        .foregroundStyle(isSelected ? Theme.background : Theme.dim)
                        .background(
                            RoundedRectangle(cornerRadius: 10, style: .continuous)
                                .fill(isSelected ? Theme.ink : Color.clear)
                        )
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .keyboardShortcut(KeyEquivalent(Character(String(index + 1))), modifiers: .command)
                .accessibilityAddTraits(isSelected ? .isSelected : [])
            }
        }
        .padding(4)
        .background(
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .fill(Theme.tile)
        )
    }
}

private struct ProviderPanel: View {
    let provider: ProviderID
    let state: ProviderState
    let now: Date
    let onRefresh: () -> Void

    var body: some View {
        VStack(spacing: 6) {
            HeaderTile(provider: provider, state: state, now: now, onRefresh: onRefresh)
            if let snapshot = state.snapshot {
                SnapshotTiles(provider: provider, snapshot: snapshot, now: now)
            } else if let message = state.errorMessage {
                ErrorTile(message: message, onRetry: onRefresh)
            } else {
                LoadingTile(text: "Loading your \(provider.displayName) usage…")
            }
        }
    }
}

private struct HeaderTile: View {
    let provider: ProviderID
    let state: ProviderState
    let now: Date
    let onRefresh: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline, spacing: 8) {
                Text(provider.displayName)
                    .font(Theme.display(22))
                    .foregroundStyle(Theme.ink)
                    .lineLimit(1)
                    .minimumScaleFactor(0.7)
                Spacer(minLength: 8)
                if let plan = state.snapshot?.plan {
                    Text(plan)
                        .font(.system(size: 11, weight: .semibold))
                        .tracking(0.7)
                        .textCase(.uppercase)
                        .foregroundStyle(Theme.ink)
                        .padding(.horizontal, 9)
                        .padding(.vertical, 3)
                        .background(Capsule().fill(Theme.tileRaised))
                        .accessibilityLabel("Plan: \(plan)")
                }
            }
            Button(action: onRefresh) {
                HStack(spacing: 6) {
                    ZStack {
                        if state.isLoading {
                            ProgressView()
                                .controlSize(.small)
                                .scaleEffect(0.55)
                        } else {
                            Image(systemName: "arrow.clockwise")
                        }
                    }
                    .frame(width: 12, height: 12)
                    Text(statusText)
                        .monospacedDigit()
                }
                .font(Theme.label(12))
                .foregroundStyle(hasError ? Theme.warn : Theme.dim)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .keyboardShortcut("r")
            .help(state.errorMessage ?? "Refresh")
            .accessibilityLabel("Refresh \(provider.displayName) usage")
        }
        .tile()
    }

    private var hasError: Bool {
        state.errorMessage != nil && state.snapshot != nil
    }

    private var statusText: String {
        if state.isLoading { return "Updating…" }
        if hasError { return "Update failed" }
        guard let fetchedAt = state.snapshot?.fetchedAt else { return "Refresh" }
        return Format.relative(fetchedAt, now: now)
    }
}

private struct SnapshotTiles: View {
    let provider: ProviderID
    let snapshot: ProviderSnapshot
    let now: Date

    var body: some View {
        VStack(spacing: 6) {
            if let dateTile = snapshot.dateTile {
                DateTiles(tile: dateTile, now: now)
            }
            if !snapshot.reportsUsage {
                NotReportedTile(provider: provider)
            }
            ForEach(snapshot.meters) { meter in
                MeterTile(meter: meter, now: now)
            }
            ForEach(snapshot.infoRows) { row in
                InfoTile(row: row)
            }
            OffersSection(offers: snapshot.offers)
        }
    }
}

private struct DateTiles: View {
    let tile: DateTile
    let now: Date

    var body: some View {
        HStack(spacing: 6) {
            valueTile(label: tile.isEstimate ? "\(tile.label) (est.)" : tile.label, value: Format.monthDay(tile.date))
            valueTile(label: "Days remaining", value: "\(Format.daysRemaining(until: tile.date, now: now))")
        }
        .fixedSize(horizontal: false, vertical: true)
        .accessibilityElement(children: .combine)
    }

    private func valueTile(label: String, value: String) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            CapsLabel(label)
                .lineLimit(1)
                .minimumScaleFactor(0.8)
            Text(value)
                .font(Theme.display(22))
                .foregroundStyle(Theme.ink)
                .lineLimit(1)
                .fixedSize()
            Spacer(minLength: 0)
        }
        .frame(maxHeight: .infinity, alignment: .top)
        .tile()
    }
}

private struct MeterTile: View {
    let meter: Meter
    let now: Date

    var body: some View {
        let tint = UsageLevel(utilization: meter.utilization).color
        VStack(alignment: .leading, spacing: 0) {
            CapsLabel(meter.title)
            Text(Format.percent(meter.utilization))
                .font(Theme.display(34))
                .foregroundStyle(Theme.ink)
            DottedBar(fraction: meter.fraction, tint: tint, height: 16)
                .padding(.top, 8)
            HStack(spacing: 8) {
                CapsLabel(Format.remaining(meter.utilization), color: tint)
                Spacer(minLength: 8)
                CapsLabel(footnote, color: tint)
                    .lineLimit(1)
                    .minimumScaleFactor(0.8)
            }
            .padding(.top, 6)
            ForEach(meter.subMeters) { sub in
                VStack(alignment: .leading, spacing: 4) {
                    HStack {
                        CapsLabel(sub.title)
                            .lineLimit(1)
                        Spacer(minLength: 8)
                        Text(Format.percent(sub.utilization))
                            .font(Theme.display(13))
                            .foregroundStyle(Theme.ink)
                    }
                    DottedBar(fraction: sub.fraction, tint: UsageLevel(utilization: sub.utilization).color, height: 8)
                }
                .padding(.top, 8)
            }
        }
        .tile()
        .accessibilityElement(children: .combine)
    }

    private var footnote: String {
        if let caption = meter.caption { return caption }
        guard let resetsAt = meter.resetsAt else { return "" }
        return Format.resetText(resetsAt, now: now)
    }
}

private struct InfoTile: View {
    let row: InfoRow

    var body: some View {
        HStack(alignment: .firstTextBaseline) {
            CapsLabel(row.title)
            Spacer(minLength: 8)
            Text(row.value)
                .font(Theme.display(18))
                .foregroundStyle(Theme.ink)
        }
        .tile()
        .accessibilityElement(children: .combine)
    }
}

private struct OffersSection: View {
    let offers: [Offer]

    var body: some View {
        if !offers.isEmpty {
            VStack(spacing: 8) {
                ForEach(offers) { offer in
                    OfferTile(offer: offer)
                }
            }
        }
    }
}

private struct OfferTile: View {
    let offer: Offer

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            CapsLabel(offer.title, color: Theme.go, size: 13)
            if let detail = detailText {
                Text(detail)
                    .font(.system(size: 13))
                    .foregroundStyle(Theme.ink.opacity(0.85))
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 11)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(
            RoundedRectangle(cornerRadius: 18, style: .continuous)
                .fill(Theme.go.opacity(0.08))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 18, style: .continuous)
                .strokeBorder(Theme.go.opacity(0.55), style: StrokeStyle(lineWidth: 1.5, dash: [5, 4]))
        )
        .accessibilityElement(children: .combine)
    }

    private var detailText: String? {
        let expiry = offer.expiresAt.map { "Expires \(Format.monthDay($0))." }
        let parts = [offer.detail, expiry].compactMap { $0 }
        return parts.isEmpty ? nil : parts.joined(separator: " ")
    }
}

private struct NotReportedTile: View {
    let provider: ProviderID

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            CapsLabel("Usage not reported")
            Text("--")
                .font(Theme.display(34))
                .foregroundStyle(Theme.dim)
            Text("You're signed in, but \(provider.displayName) isn't sharing usage numbers right now. Check it on the web.")
                .font(.system(size: 13))
                .foregroundStyle(Theme.ink.opacity(0.85))
                .fixedSize(horizontal: false, vertical: true)
        }
        .tile()
    }
}

private struct ErrorTile: View {
    let message: String
    let onRetry: () -> Void

    var body: some View {
        VStack(spacing: 12) {
            Image(systemName: "exclamationmark.triangle")
                .font(.system(size: 22))
                .foregroundStyle(Theme.dim)
            Text(message)
                .font(.system(size: 13))
                .foregroundStyle(Theme.ink)
                .multilineTextAlignment(.center)
                .fixedSize(horizontal: false, vertical: true)
            Button("Try again", action: onRetry)
                .buttonStyle(PillButtonStyle(kind: .secondary))
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 12)
        .tile()
    }
}

private struct LoadingTile: View {
    let text: String

    var body: some View {
        VStack(spacing: 10) {
            ProgressView()
                .controlSize(.small)
            CapsLabel(text)
                .multilineTextAlignment(.center)
        }
        .frame(maxWidth: .infinity, minHeight: 120)
        .tile()
    }
}

private struct NoProvidersView: View {
    let isChecking: Bool
    let onCheck: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("No AI tools found")
                .font(Theme.display(20))
                .foregroundStyle(Theme.ink)
            Text("Limit Testing reads the sign-in your AI tools already saved on this Mac. Sign in to one of these, then check again.")
                .font(.system(size: 13))
                .foregroundStyle(Theme.ink.opacity(0.85))
                .fixedSize(horizontal: false, vertical: true)
            ForEach(ProviderID.allCases) { provider in
                VStack(alignment: .leading, spacing: 2) {
                    CapsLabel(provider.displayName, color: Theme.ink)
                    Text(provider.setupHint)
                        .font(.system(size: 12))
                        .foregroundStyle(Theme.dim)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            Button(isChecking ? "Checking…" : "Check again", action: onCheck)
                .buttonStyle(PillButtonStyle(kind: .secondary))
        }
        .tile()
    }
}

private struct ActionsRow: View {
    let provider: ProviderID?

    var body: some View {
        HStack(spacing: 8) {
            if let provider {
                Button(provider.openTitle) {
                    NSWorkspace.shared.open(provider.chatURL)
                }
                .buttonStyle(PillButtonStyle(kind: .primary))
            } else {
                Spacer()
            }
            Button("Quit") {
                NSApp.terminate(nil)
            }
            .buttonStyle(PillButtonStyle(kind: .secondary))
            .keyboardShortcut("q")
        }
    }
}

private struct FooterRow: View {
    let message: String

    var body: some View {
        HStack(spacing: 8) {
            Text(message)
                .foregroundStyle(Theme.warn)
                .lineLimit(1)
                .truncationMode(.tail)
                .help(message)
            Spacer(minLength: 8)
            Text("v\(AppInfo.version)")
                .foregroundStyle(Theme.dim.opacity(0.7))
        }
        .font(.system(size: 11))
    }
}
