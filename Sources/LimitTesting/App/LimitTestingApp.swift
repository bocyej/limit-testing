import SwiftUI

@main
struct LimitTestingApp: App {
    @State private var store = UsageStore()

    init() {
        FontRegistry.registerBundledFonts()
    }

    var body: some Scene {
        MenuBarExtra {
            PopoverView(store: store)
        } label: {
            Image(nsImage: RobotIcon.menuBarImage)
                .accessibilityLabel(AppInfo.name)
        }
        .menuBarExtraStyle(.window)
    }
}
