import Foundation

enum ProviderID: String, CaseIterable, Identifiable {
    case claude
    case chatgpt
    case gemini
    case copilot

    var id: String { rawValue }

    var displayName: String {
        switch self {
        case .claude: return "Claude"
        case .chatgpt: return "ChatGPT"
        case .gemini: return "Gemini"
        case .copilot: return "Copilot"
        }
    }

    var openTitle: String {
        "Open \(displayName)"
    }

    var chatURL: URL {
        switch self {
        case .claude: return URL(string: "https://claude.ai/chat")!
        case .chatgpt: return URL(string: "https://chatgpt.com")!
        case .gemini: return URL(string: "https://gemini.google.com/app")!
        case .copilot: return URL(string: "https://github.com/copilot")!
        }
    }

    var setupHint: String {
        switch self {
        case .claude: return "Run claude in Terminal and sign in with your Claude account."
        case .chatgpt: return "Run codex in Terminal and sign in with ChatGPT."
        case .gemini: return "Run gemini in Terminal and choose Sign in with Google."
        case .copilot: return "Run gh auth login in Terminal, or sign in to Copilot in your editor."
        }
    }

    var expiredHint: String {
        switch self {
        case .claude: return "Your Claude Code sign-in expired. Run claude in Terminal to renew it."
        case .chatgpt: return "Your Codex sign-in expired. Run codex in Terminal to renew it."
        case .gemini: return "Your Gemini CLI sign-in expired. Run gemini in Terminal to renew it."
        case .copilot: return "Your GitHub sign-in expired. Run gh auth login in Terminal to renew it."
        }
    }
}
