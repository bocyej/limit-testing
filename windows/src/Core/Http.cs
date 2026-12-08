using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace LimitTesting;

enum HttpErrorKind
{
    Unauthorized,
    Forbidden,
    RateLimited,
    NotFound,
    Status,
    Invalid
}

sealed class HttpError : Exception
{
    public HttpError(HttpErrorKind kind, int statusCode = 0) : base($"HTTP {kind} {statusCode}")
    {
        Kind = kind;
        StatusCode = statusCode;
    }

    public HttpErrorKind Kind { get; }
    public int StatusCode { get; }
}

static class Http
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        AutomaticDecompression = DecompressionMethods.All
    })
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    public static Task<JsonObject> GetAsync(string url, IReadOnlyDictionary<string, string> headers) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, url), headers);

    public static Task<JsonObject> PostJsonAsync(string url, IReadOnlyDictionary<string, string> headers, JsonObject body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        return SendAsync(request, headers);
    }

    public static Task<JsonObject> PostFormAsync(string url, IReadOnlyDictionary<string, string> form)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(form)
        };
        return SendAsync(request, new Dictionary<string, string>());
    }

    private static async Task<JsonObject> SendAsync(HttpRequestMessage request, IReadOnlyDictionary<string, string> headers)
    {
        using (request)
        {
            request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
            request.Headers.TryAddWithoutValidation("Accept", "application/json");
            foreach (var header in headers)
            {
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            using var response = await Client.SendAsync(request).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (status == 401) throw new HttpError(HttpErrorKind.Unauthorized, status);
            if (status == 403) throw new HttpError(HttpErrorKind.Forbidden, status);
            if (status == 404) throw new HttpError(HttpErrorKind.NotFound, status);
            if (status == 429) throw new HttpError(HttpErrorKind.RateLimited, status);
            if (status < 200 || status >= 300) throw new HttpError(HttpErrorKind.Status, status);

            var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return Json.Parse(text) ?? throw new HttpError(HttpErrorKind.Invalid, status);
        }
    }
}
