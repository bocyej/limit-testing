import AppKit
import CoreText
import SwiftUI

enum Theme {
    static let background = Color(red: 0.039, green: 0.039, blue: 0.043)
    static let tile = Color(red: 0.110, green: 0.110, blue: 0.118)
    static let tileRaised = Color(red: 0.149, green: 0.149, blue: 0.157)
    static let ink = Color(red: 0.961, green: 0.961, blue: 0.969)
    static let dim = Color(red: 0.604, green: 0.604, blue: 0.627)
    static let go = Color(red: 0.188, green: 0.820, blue: 0.345)
    static let warn = Color(red: 1.0, green: 0.702, blue: 0.251)
    static let stop = Color(red: 1.0, green: 0.271, blue: 0.227)
    static let remainderOpacity = 0.32

    static func display(_ size: CGFloat) -> Font {
        if FontRegistry.hasDisplayFont {
            return .custom(FontRegistry.displayFontName, fixedSize: size)
        }
        return .system(size: size, weight: .bold, design: .monospaced)
    }

    static func label(_ size: CGFloat = 12) -> Font {
        .system(size: size, weight: .medium)
    }
}

extension UsageLevel {
    var color: Color {
        switch self {
        case .normal: return Theme.go
        case .high: return Theme.warn
        case .critical: return Theme.stop
        }
    }
}

enum FontRegistry {
    static let displayFontName = "SpaceMono-Bold"
    private(set) static var hasDisplayFont = false

    static func registerBundledFonts() {
        if let folder = Bundle.main.resourceURL?.appendingPathComponent("Fonts", isDirectory: true),
           let files = try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil) {
            for file in files where ["ttf", "otf"].contains(file.pathExtension.lowercased()) {
                CTFontManagerRegisterFontsForURL(file as CFURL, .process, nil)
            }
        }
        hasDisplayFont = NSFont(name: displayFontName, size: 12) != nil
    }
}

struct CapsLabel: View {
    let text: String
    var color: Color = Theme.dim
    var size: CGFloat = 12

    init(_ text: String, color: Color = Theme.dim, size: CGFloat = 12) {
        self.text = text
        self.color = color
        self.size = size
    }

    var body: some View {
        Text(text)
            .font(Theme.label(size))
            .tracking(0.8)
            .textCase(.uppercase)
            .foregroundStyle(color)
    }
}

struct TileBackground: ViewModifier {
    var fill: Color = Theme.tile

    func body(content: Content) -> some View {
        content
            .padding(.horizontal, 14)
            .padding(.vertical, 11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(
                RoundedRectangle(cornerRadius: 18, style: .continuous)
                    .fill(fill)
            )
    }
}

extension View {
    func tile(_ fill: Color = Theme.tile) -> some View {
        modifier(TileBackground(fill: fill))
    }
}

struct PillButtonStyle: ButtonStyle {
    enum Kind {
        case primary
        case secondary
    }

    let kind: Kind

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: 13, weight: .semibold))
            .tracking(0.6)
            .textCase(.uppercase)
            .padding(.horizontal, 18)
            .frame(maxWidth: kind == .primary ? .infinity : nil, minHeight: 40)
            .foregroundStyle(kind == .primary ? Theme.background : Theme.ink)
            .background(
                RoundedRectangle(cornerRadius: 14, style: .continuous)
                    .fill(kind == .primary ? Theme.ink : Theme.tile)
            )
            .contentShape(Rectangle())
            .opacity(configuration.isPressed ? 0.8 : 1)
            .scaleEffect(configuration.isPressed ? 0.98 : 1)
    }
}
