import Foundation

enum AppInfo {
    static let name = "Limit Testing"
    static let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "dev"
    static let userAgent = "LimitTesting/\(version)"
    static let homeDirectory = FileManager.default.homeDirectoryForCurrentUser
}
