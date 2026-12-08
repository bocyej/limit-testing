using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace LimitTesting;

enum ProviderErrorKind
{
    NotSignedIn,
    SignInExpired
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
    public const string ChatUrl = "https://claude.ai/chat";

    public static string For(Exception error) => error switch
    {
        ProviderException { Kind: ProviderErrorKind.NotSignedIn } => "Sign in to Claude Code to see your usage. Run claude in a terminal and sign in with your Claude account.",
        ProviderException { Kind: ProviderErrorKind.SignInExpired } => "Your Claude Code sign-in expired. Run claude in a terminal to renew it.",
        HttpError { Kind: HttpErrorKind.Unauthorized or HttpErrorKind.Forbidden } => "Your Claude Code sign-in expired. Run claude in a terminal to renew it.",
        HttpError { Kind: HttpErrorKind.RateLimited } => "Claude is limiting requests. Trying again in 5 minutes.",
        HttpRequestException => "Couldn't reach Claude. Check your connection; trying again in 5 minutes.",
        TaskCanceledException => "Couldn't reach Claude. Trying again in 5 minutes.",
        _ => "Couldn't read your usage. Trying again in 5 minutes."
    };
}
