import Foundation

enum AppInfo {
    static let name = "Limit Testing"
    static let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "dev"
    static let chatURL = URL(string: "https://claude.ai/chat")!
}
