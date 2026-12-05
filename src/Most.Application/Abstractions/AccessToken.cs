namespace Most.Application.Abstractions;

/// <summary>A signed JWT access token and the moment it stops being accepted.</summary>
public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);
