import SwiftUI

struct UsageMeter: View {
    let fraction: Double
    let tint: Color

    @Environment(\.accessibilityReduceMotion) private var reduceMotion

    var body: some View {
        GeometryReader { proxy in
            ZStack(alignment: .leading) {
                Capsule().fill(Color.primary.opacity(0.1))
                Capsule()
                    .fill(tint)
                    .frame(width: fillWidth(in: proxy.size.width))
            }
        }
        .frame(height: 6)
        .animation(reduceMotion ? nil : Animation.spring(duration: 0.4, bounce: 0), value: fraction)
        .accessibilityHidden(true)
    }

    private func fillWidth(in width: CGFloat) -> CGFloat {
        let clamped = min(max(fraction, 0), 1)
        guard clamped > 0 else { return 0 }
        return max(width * clamped, 6)
    }
}

extension UsageLevel {
    var tint: Color {
        switch self {
        case .normal:
            return .accentColor
        case .high:
            return .orange
        case .critical:
            return .red
        }
    }
}
