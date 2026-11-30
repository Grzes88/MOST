using Microsoft.AspNetCore.Http;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Auth;

/// <summary>
/// The refresh token travels only in this cookie: HttpOnly (no JavaScript access), Secure, SameSite=Strict
/// and limited to <c>/api/account</c>, so it is sent only to sign-in, refresh and sign-out.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "most_refresh_token";
    public const string Path = "/api/account";

    public static void Append(HttpResponse response, IssuedRefreshToken token)
        => response.Cookies.Append(Name, token.Token, Options(token.ExpiresAt));

    public static string? Read(HttpRequest request)
        => request.Cookies.TryGetValue(Name, out var value) ? value : null;

    public static void Delete(HttpResponse response)
        => response.Cookies.Delete(Name, Options(expiresAt: null));

    private static CookieOptions Options(DateTimeOffset? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt,
        IsEssential = true
    };
}
