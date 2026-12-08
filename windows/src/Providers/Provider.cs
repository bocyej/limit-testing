using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace LimitTesting;

enum ProviderId
{
    Claude,
    ChatGpt,
    Gemini,
    Copilot
}

static class ProviderInfo
{
    public static readonly ProviderId[] All = { ProviderId.Claude, ProviderId.ChatGpt, ProviderId.Gemini, ProviderId.Copilot };

    public static string Name(ProviderId id) => id switch
    {
        ProviderId.Claude => "Claude",
        ProviderId.ChatGpt => "ChatGPT",
        ProviderId.Gemini => "Gemini",
        _ => "Copilot"
    };

    public static string OpenTitle(ProviderId id) => $"Open {Name(id)}";

    public static string ChatUrl(ProviderId id) => id switch
    {
        ProviderId.Claude => "https://claude.ai/chat",
        ProviderId.ChatGpt => "https://chatgpt.com",
        ProviderId.Gemini => "https://gemini.google.com/app",
        _ => "https://github.com/copilot"
    };

    public static string SetupHint(ProviderId id) => id switch
    {
        ProviderId.Claude => "Run claude in a terminal and sign in with your Claude account.",
        ProviderId.ChatGpt => "Run codex in a terminal and sign in with ChatGPT.",
        ProviderId.Gemini => "Run gemini in a terminal and choose Login with Google.",
        _ => "Run gh auth login in a terminal, or sign in to Copilot in your editor."
    };

    public static string ExpiredHint(ProviderId id) => id switch
    {
        ProviderId.Claude => "Your Claude Code sign-in expired. Run claude in a terminal to renew it.",
        ProviderId.ChatGpt => "Your Codex sign-in expired. Run codex in a terminal to renew it.",
        ProviderId.Gemini => "Your Gemini CLI sign-in expired. Run gemini in a terminal to renew it.",
        _ => "Your GitHub sign-in expired. Run gh auth login in a terminal to renew it."
    };
}

interface IUsageProvider
{
    Task<bool> HasCredentialsAsync();
    Task<ProviderSnapshot> FetchAsync();
}

enum ProviderErrorKind
{
    NotSignedIn,
    SignInExpired,
    NoSubscription
}

sealed class ProviderException : Exception
{
    public ProviderException(ProviderErrorKind kind) : base(kind.ToString())
    {
        Kind = kind;
    }

    public ProviderErrorKind Kind { get; }
}

static class ProviderMessages
{
    public static string For(Exception error, ProviderId id)
    {
        var name = ProviderInfo.Name(id);
        return error switch
        {
            ProviderException { Kind: ProviderErrorKind.NotSignedIn } => ProviderInfo.SetupHint(id),
            ProviderException { Kind: ProviderErrorKind.SignInExpired } => ProviderInfo.ExpiredHint(id),
            HttpError { Kind: HttpErrorKind.Unauthorized } => ProviderInfo.ExpiredHint(id),
            ProviderException { Kind: ProviderErrorKind.NoSubscription } => $"{name} isn't active on this account.",
            HttpError { Kind: HttpErrorKind.Forbidden } => $"{name} isn't active on this account.",
            HttpError { Kind: HttpErrorKind.RateLimited } => $"{name} is limiting requests. Trying again in 5 minutes.",
            HttpRequestException => $"Couldn't reach {name}. Check your connection; trying again in 5 minutes.",
            TaskCanceledException => $"Couldn't reach {name}. Trying again in 5 minutes.",
            _ => $"Couldn't read your {name} usage. Trying again in 5 minutes."
        };
    }
}
