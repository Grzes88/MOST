using Most.Core.Entities.Identity;

namespace Most.Application.Abstractions;

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }

    /// <summary>How long a rotated refresh token may be presented again without being treated as stolen.</summary>
    TimeSpan RefreshTokenReuseGracePeriod { get; }

    /// <summary>Creates a signed access token identifying <paramref name="user"/> (no permissions or operator flag).</summary>
    AccessToken CreateAccessToken(User user);

    IssuedRefreshToken CreateRefreshToken();

    /// <summary>Hashes a refresh token received from a client, to look it up.</summary>
    string HashRefreshToken(string token);
}
