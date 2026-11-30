using Most.Application.Abstractions;

namespace Most.Application.Features.Identity.Account.Models;

/// <summary>
/// Result of signing in or refreshing: the access token goes into the response body,
/// the refresh token only into the HttpOnly cookie.
/// </summary>
public sealed record AuthSession(AccessToken AccessToken, IssuedRefreshToken RefreshToken);
