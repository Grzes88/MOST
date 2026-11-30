namespace Most.Application.Abstractions;

/// <summary>
/// A new refresh token: <paramref name="Token"/> goes to the client (cookie) once,
/// only <paramref name="Hash"/> is stored.
/// </summary>
public sealed record IssuedRefreshToken(string Token, string Hash, DateTimeOffset ExpiresAt);
