namespace Most.Core.Entities.Identity;

/// <summary>
/// A refresh token issued to a user. Only the hash of the token is stored; the token itself lives in a cookie.
/// Each refresh replaces the token (rotation); using a revoked token again means it leaked.
/// </summary>
public sealed class RefreshToken
{
    public const int TokenHashLength = 64;

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    private RefreshToken() { } // EF Core

    public static RefreshToken Create(Guid userId, string tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);

        return new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAt = now,
            ExpiresAt = now + lifetime
        };
    }

    public bool IsRevoked => RevokedAt is not null;

    public bool IsActive(DateTimeOffset now) => !IsRevoked && now < ExpiresAt;

    /// <summary>
    /// True when the token was replaced by rotation less than <paramref name="gracePeriod"/> ago,
    /// so presenting it again is most likely a concurrent refresh rather than theft.
    /// </summary>
    public bool WasRotatedWithin(DateTimeOffset now, TimeSpan gracePeriod)
        => ReplacedByTokenHash is not null && RevokedAt is { } revokedAt && now - revokedAt < gracePeriod;

    /// <summary>Revokes the token; a no-op when it is already revoked, so the first revocation is kept.</summary>
    public void Revoke(DateTimeOffset now, string? replacedByTokenHash = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = now;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}
