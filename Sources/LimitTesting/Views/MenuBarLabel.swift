import AppKit
import SwiftUI

struct MenuBarLabel: View {
    let store: UsageStore

    var body: some View {
        Image(nsImage: RobotIcon.image)
            .accessibilityLabel(AppInfo.name)
    }
}

enum RobotIcon {
    static let image = make()

    private static func make() -> NSImage {
        let image = NSImage(size: NSSize(width: 18, height: 18), flipped: true) { _ in
            NSColor.black.setStroke()

            let antennas = NSBezierPath()
            antennas.move(to: NSPoint(x: 6.5, y: 4.5))
            antennas.line(to: NSPoint(x: 6.5, y: 1.6))
            antennas.move(to: NSPoint(x: 11.5, y: 4.5))
            antennas.line(to: NSPoint(x: 11.5, y: 1.6))
            RobotIcon.stroke(antennas)

            NSGraphicsContext.saveGraphicsState()
            let outsideGoggle = NSBezierPath(rect: NSRect(x: 0, y: 0, width: 18, height: 7.1))
            outsideGoggle.append(NSBezierPath(rect: NSRect(x: 0, y: 10.9, width: 18, height: 7.1)))
            outsideGoggle.addClip()
            RobotIcon.stroke(NSBezierPath(roundedRect: NSRect(x: 3.5, y: 4.5, width: 11, height: 11), xRadius: 2.5, yRadius: 2.5))
            NSGraphicsContext.restoreGraphicsState()

            RobotIcon.stroke(NSBezierPath(roundedRect: NSRect(x: 1.5, y: 7.1, width: 15, height: 3.8), xRadius: 1, yRadius: 1))

            let mouth = NSBezierPath()
            mouth.move(to: NSPoint(x: 7, y: 13.2))
            mouth.line(to: NSPoint(x: 11, y: 13.2))
            RobotIcon.stroke(mouth)
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = AppInfo.name
        return image
    }

    private static func stroke(_ path: NSBezierPath) {
        path.lineWidth = 1.4
        path.lineCapStyle = .round
        path.lineJoinStyle = .round
        path.stroke()
    }
}
