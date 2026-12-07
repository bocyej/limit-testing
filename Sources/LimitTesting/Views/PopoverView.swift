import AppKit
import SwiftUI

struct PopoverView: View {
    let store: UsageStore

    var body: some View {
        TimelineView(.periodic(from: .now, by: 30)) { context in
            VStack(alignment: .leading, spacing: 0) {
                HeaderView(store: store, now: context.date)
                if let snapshot = store.snapshot {
                    SnapshotView(snapshot: snapshot, now: context.date)
                } else {
                    PlaceholderView(store: store)
                }
                FooterView(store: store)
            }
            .padding(14)
        }
        .frame(width: 320)
        .onAppear { store.refreshIfStale() }
    }
}

private struct HeaderView: View {
    let store: UsageStore
    let now: Date

    var body: some View {
        HStack(spacing: 8) {
            Text(AppInfo.name)
                .font(.system(size: 15, weight: .semibold))
            if let plan = store.snapshot?.plan {
                PlanBadge(plan: plan)
            }
            Spacer(minLength: 8)
            Button {
                Task { await store.refresh() }
            } label: {
                HStack(spacing: 4) {
                    ZStack {
                        if isLoading {
                            ProgressView()
                                .controlSize(.small)
                                .scaleEffect(0.6)
                        } else {
                            Image(systemName: "arrow.clockwise")
                        }
                    }
                    .frame(width: 12, height: 12)
                    Text(statusText)
                        .monospacedDigit()
                }
                .font(.caption)
                .foregroundStyle(hasError ? Color.orange : Color.secondary)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .keyboardShortcut("r")
            .help(store.errorMessage ?? "Refresh")
            .accessibilityLabel("Refresh usage")
        }
        .padding(.bottom, 12)
    }

    private var isLoading: Bool {
        store.status == .loading
    }

    private var hasError: Bool {
        store.errorMessage != nil && store.snapshot != nil
    }

    private var statusText: String {
        if isLoading { return "Updating…" }
        if hasError { return "Update failed" }
        guard let fetchedAt = store.snapshot?.fetchedAt else { return "" }
        return Format.relative(fetchedAt, now: now)
    }
}

private struct PlanBadge: View {
    let plan: String

    var body: some View {
        Text(label)
            .font(.system(size: 11, weight: .medium))
            .foregroundStyle(Color.accentColor)
            .padding(.horizontal, 8)
            .padding(.vertical, 2)
            .background(
                RoundedRectangle(cornerRadius: 6, style: .continuous)
                    .fill(Color.accentColor.opacity(0.15))
            )
            .accessibilityLabel(label)
    }

    private var label: String {
        plan.lowercased().hasSuffix("plan") ? plan : "\(plan) Plan"
    }
}

private struct SnapshotView: View {
    let snapshot: UsageSnapshot
    let now: Date

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let renewal = snapshot.renewal {
                RenewalCard(renewal: renewal, now: now)
            }
            if let session = snapshot.session {
                SectionDivider()
                UsageSection(
                    title: "Current session",
                    window: session,
                    leading: sessionFootnote(session),
                    trailing: nil
                )
            }
            if let weekly = snapshot.weekly {
                SectionDivider()
                VStack(alignment: .leading, spacing: 10) {
                    UsageSection(
                        title: "This week",
                        window: weekly,
                        leading: "All models",
                        trailing: weekly.resetsAt.map { "Resets \(Format.weekdayTime($0))" }
                    )
                    ForEach(snapshot.models) { model in
                        ModelRow(model: model)
                    }
                }
            }
            if !snapshot.offers.isEmpty {
                SectionDivider()
                OffersView(offers: snapshot.offers)
            }
        }
    }

    private func sessionFootnote(_ session: UsageWindow) -> String {
        guard let resetsAt = session.resetsAt, resetsAt > now else {
            return "Starts with your next message"
        }
        return "Resets in \(Format.countdown(to: resetsAt, now: now))"
    }
}

private struct SectionDivider: View {
    var body: some View {
        Divider().padding(.vertical, 10)
    }
}

private struct RenewalCard: View {
    let renewal: Renewal
    let now: Date

    var body: some View {
        HStack(alignment: .firstTextBaseline) {
            Text("Renews \(Format.monthDay(renewal.date))")
                .font(.caption)
                .foregroundStyle(.secondary)
            Spacer()
            Text(Format.daysUntil(renewal.date, now: now))
                .font(.caption)
                .foregroundStyle(.secondary)
        }
        .accessibilityElement(children: .combine)
    }
}

private struct UsageSection: View {
    let title: String
    let window: UsageWindow
    let leading: String?
    let trailing: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(alignment: .firstTextBaseline) {
                Text(title)
                Spacer()
                Text(Format.percent(window.utilization))
                    .fontWeight(.semibold)
                    .monospacedDigit()
            }
            UsageMeter(fraction: window.fraction, tint: UsageLevel(utilization: window.utilization).tint)
            HStack {
                if let leading {
                    Text(leading)
                }
                Spacer()
                if let trailing {
                    Text(trailing)
                }
            }
            .font(.caption)
            .foregroundStyle(.secondary)
        }
        .accessibilityElement(children: .combine)
    }
}

private struct ModelRow: View {
    let model: ModelUsage

    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            HStack {
                Text(model.name)
                Spacer()
                Text(Format.percent(model.window.utilization))
                    .monospacedDigit()
            }
            .font(.caption)
            .foregroundStyle(.secondary)
            UsageMeter(fraction: model.window.fraction, tint: UsageLevel(utilization: model.window.utilization).tint)
        }
        .accessibilityElement(children: .combine)
    }
}

private struct OffersView: View {
    let offers: [Offer]

    var body: some View {
        VStack(spacing: 8) {
            ForEach(offers) { offer in
                OfferCard(offer: offer)
            }
        }
    }
}

private struct OfferCard: View {
    let offer: Offer

    var body: some View {
        HStack(alignment: .top, spacing: 10) {
            Image(systemName: "gift")
                .font(.system(size: 16))
                .foregroundStyle(Color.green)
            VStack(alignment: .leading, spacing: 2) {
                Text(offer.title)
                    .fontWeight(.semibold)
                    .foregroundStyle(Color.green)
                if let detail = detailText {
                    Text(detail)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            Spacer(minLength: 0)
        }
        .padding(10)
        .background(
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .fill(Color.green.opacity(0.12))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .strokeBorder(Color.green.opacity(0.3), lineWidth: 0.5)
        )
        .accessibilityElement(children: .combine)
    }

    private var detailText: String? {
        let expiry = offer.expiresAt.map { "Expires \(Format.monthDay($0))." }
        let parts = [offer.detail, expiry].compactMap { $0 }
        return parts.isEmpty ? nil : parts.joined(separator: " ")
    }
}

private struct PlaceholderView: View {
    let store: UsageStore

    var body: some View {
        VStack(spacing: 10) {
            if store.needsSignIn {
                Image(systemName: "person.crop.circle.badge.exclamationmark")
                    .font(.system(size: 28))
                    .foregroundStyle(.secondary)
                Text("Sign in to Claude Code")
                    .fontWeight(.semibold)
                Text("Run claude in Terminal and sign in with your Claude account. This app reads that sign-in to show your usage.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
                retryButton
            } else if let message = store.errorMessage {
                Image(systemName: "exclamationmark.triangle")
                    .font(.system(size: 28))
                    .foregroundStyle(.secondary)
                Text(message)
                    .font(.callout)
                    .multilineTextAlignment(.center)
                    .fixedSize(horizontal: false, vertical: true)
                retryButton
            } else {
                ProgressView()
                    .controlSize(.small)
                Text("Loading your usage…")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
        }
        .frame(maxWidth: .infinity, minHeight: 200)
    }

    private var retryButton: some View {
        Button("Try again") {
            Task { await store.refresh() }
        }
        .controlSize(.small)
    }
}

private struct FooterView: View {
    let store: UsageStore

    var body: some View {
        VStack(spacing: 6) {
            Divider()
                .padding(.top, 10)
            HStack(spacing: 8) {
                Text("v\(AppInfo.version)")
                    .font(.system(size: 11))
                    .foregroundStyle(.tertiary)
                Spacer()
                Button("Open chat") {
                    NSWorkspace.shared.open(AppInfo.chatURL)
                }
                Button("Quit") {
                    NSApp.terminate(nil)
                }
                .keyboardShortcut("q")
            }
            .controlSize(.small)
            .padding(.top, 4)
            if let footerMessage {
                Text(footerMessage)
                    .font(.system(size: 11))
                    .foregroundStyle(Color.orange)
                    .lineLimit(1)
                    .truncationMode(.tail)
                    .help(footerMessage)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
        }
    }

    private var footerMessage: String? {
        guard store.snapshot != nil else { return nil }
        return store.errorMessage
    }
}
