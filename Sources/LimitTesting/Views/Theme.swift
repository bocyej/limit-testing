import AppKit
import CoreText
import SwiftUI

enum Theme {
    static let background = dynamic(light: 0xF2F2F7, dark: 0x0A0A0B)
    static let tile = dynamic(light: 0xFFFFFF, dark: 0x1C1C1E)
    static let tileRaised = dynamic(light: 0xE5E5EA, dark: 0x262628)
    static let ink = dynamic(light: 0x1C1C1E, dark: 0xF5F5F7)
    static let dim = dynamic(light: 0x6E6E73, dark: 0x9A9AA0)
    static let go = dynamic(light: 0x1A7F37, dark: 0x30D158)
    static let warn = dynamic(light: 0xB25000, dark: 0xFFB340)
    static let stop = dynamic(light: 0xC9252D, dark: 0xFF453A)
    static let remainderOpacity = 0.32
    static let gap: CGFloat = 8

    static func display(_ size: CGFloat) -> Font {
        if FontRegistry.hasDisplayFont {
            return .custom(FontRegistry.displayFontName, fixedSize: size)
        }
        return .system(size: size, weight: .bold, design: .monospaced)
    }

    static func label(_ size: CGFloat = 12) -> Font {
        .system(size: size, weight: .medium)
    }

    static func displayTrim(_ size: CGFloat) -> (top: CGFloat, bottom: CGFloat) {
        let font = FontRegistry.hasDisplayFont
            ? NSFont(name: FontRegistry.displayFontName, size: size)
            : NSFont.monospacedSystemFont(ofSize: size, weight: .bold)
        guard let font else { return (0, 0) }
        let lineHeight = NSLayoutManager().defaultLineHeight(for: font)
        let keep: CGFloat = 3
        return (
            top: max(0, font.ascender - font.capHeight - keep),
            bottom: max(0, lineHeight - font.ascender - keep)
        )
    }

    private static func dynamic(light: UInt32, dark: UInt32) -> Color {
        Color(nsColor: NSColor(name: nil) { appearance in
            let isDark = appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
            return color(isDark ? dark : light)
        })
    }

    private static func color(_ hex: UInt32) -> NSColor {
        NSColor(
            srgbRed: CGFloat((hex >> 16) & 0xFF) / 255,
            green: CGFloat((hex >> 8) & 0xFF) / 255,
            blue: CGFloat(hex & 0xFF) / 255,
            alpha: 1
        )
    }
}

enum ThemeChoice: String, CaseIterable, Identifiable {
    case light
    case auto
    case dark

    static let storageKey = "theme"

    var id: String { rawValue }

    var title: String {
        switch self {
        case .light: return "Light"
        case .auto: return "Auto"
        case .dark: return "Dark"
        }
    }

    var symbol: String {
        switch self {
        case .light: return "sun.max.fill"
        case .auto: return "circle.lefthalf.filled"
        case .dark: return "moon.fill"
        }
    }

    var colorScheme: ColorScheme? {
        switch self {
        case .light: return .light
        case .auto: return nil
        case .dark: return .dark
        }
    }
}

struct ThemeSwitch: View {
    @Binding var selection: ThemeChoice
    @Namespace private var thumb

    var body: some View {
        HStack(spacing: 2) {
            ForEach(ThemeChoice.allCases) { choice in
                let isOn = choice == selection
                Button {
                    withAnimation(.snappy(duration: 0.2)) { selection = choice }
                } label: {
                    Image(systemName: choice.symbol)
                        .font(.system(size: 11, weight: .semibold))
                        .frame(width: 30, height: 24)
                        .foregroundStyle(isOn ? Theme.background : Theme.dim)
                        .background {
                            if isOn {
                                Capsule()
                                    .fill(Theme.ink)
                                    .matchedGeometryEffect(id: "thumb", in: thumb)
                            }
                        }
                        .contentShape(Capsule())
                }
                .buttonStyle(.plain)
                .help("\(choice.title) theme")
                .accessibilityLabel("\(choice.title) theme")
                .accessibilityAddTraits(isOn ? .isSelected : [])
            }
        }
        .padding(3)
        .background(Capsule().fill(Theme.tile))
    }
}

struct SchemeOverride: ViewModifier {
    let scheme: ColorScheme?
    @Environment(\.colorScheme) private var system

    func body(content: Content) -> some View {
        content.environment(\.colorScheme, scheme ?? system)
    }
}

struct DisplayText: ViewModifier {
    let size: CGFloat

    func body(content: Content) -> some View {
        let trim = Theme.displayTrim(size)
        content
            .font(Theme.display(size))
            .padding(.top, -trim.top)
            .padding(.bottom, -trim.bottom)
    }
}

extension View {
    func displayFont(_ size: CGFloat) -> some View {
        modifier(DisplayText(size: size))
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
