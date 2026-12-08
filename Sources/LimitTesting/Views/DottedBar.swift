import SwiftUI

struct DottedBar: View {
    let fraction: Double
    let tint: Color
    var height: CGFloat = 20

    private static let spacing: CGFloat = 5
    private static let radius: CGFloat = 1.05

    var body: some View {
        Canvas { context, size in
            let clamped = min(max(fraction, 0), 1)
            let filledWidth = size.width * clamped
            var dots = Path()
            var y = Self.spacing / 2
            while y < size.height {
                var x = Self.spacing / 2
                while x < size.width {
                    if x - Self.radius > filledWidth {
                        dots.addEllipse(in: CGRect(
                            x: x - Self.radius,
                            y: y - Self.radius,
                            width: Self.radius * 2,
                            height: Self.radius * 2
                        ))
                    }
                    x += Self.spacing
                }
                y += Self.spacing
            }
            context.fill(dots, with: .color(tint.opacity(Theme.remainderOpacity)))
            if filledWidth > 0 {
                context.fill(Path(CGRect(x: 0, y: 0, width: filledWidth, height: size.height)), with: .color(tint))
            }
        }
        .frame(height: height)
        .accessibilityHidden(true)
    }
}
