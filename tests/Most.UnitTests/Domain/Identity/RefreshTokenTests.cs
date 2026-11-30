using Most.Core.Entities.Identity;

namespace Most.UnitTests.Domain.Identity;

public sealed class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.CreateVersion7();

    [Fact]
    public void Create_IsActiveUntilExpiry()
    {
        var token = RefreshToken.Create(UserId, "hash", Now, TimeSpan.FromDays(14));

        token.ExpiresAt.ShouldBe(Now.AddDays(14));
        token.IsActive(Now).ShouldBeTrue();
        token.IsActive(Now.AddDays(14)).ShouldBeFalse();
    }

    [Fact]
    public void Revoke_DeactivatesAndRecordsReplacement()
    {
        var token = RefreshToken.Create(UserId, "hash", Now, TimeSpan.FromDays(14));

        token.Revoke(Now.AddHours(1), "next-hash");

        token.IsRevoked.ShouldBeTrue();
        token.IsActive(Now.AddHours(2)).ShouldBeFalse();
        token.RevokedAt.ShouldBe(Now.AddHours(1));
        token.ReplacedByTokenHash.ShouldBe("next-hash");
    }

    [Fact]
    public void Revoke_Twice_KeepsFirstRevocation()
    {
        var token = RefreshToken.Create(UserId, "hash", Now, TimeSpan.FromDays(14));
        token.Revoke(Now.AddHours(1), "first");

        token.Revoke(Now.AddHours(2), "second");

        token.RevokedAt.ShouldBe(Now.AddHours(1));
        token.ReplacedByTokenHash.ShouldBe("first");
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(29, true)]
    [InlineData(30, false)]
    [InlineData(120, false)]
    public void WasRotatedWithin_OnlyForRecentRotation(int secondsLater, bool expected)
    {
        var token = RefreshToken.Create(UserId, "hash", Now, TimeSpan.FromDays(14));
        token.Revoke(Now, "next-hash");

        token.WasRotatedWithin(Now.AddSeconds(secondsLater), TimeSpan.FromSeconds(30)).ShouldBe(expected);
    }

    [Fact]
    public void WasRotatedWithin_FalseForRevocationWithoutSuccessor()
    {
        var token = RefreshToken.Create(UserId, "hash", Now, TimeSpan.FromDays(14));
        token.Revoke(Now);

        token.WasRotatedWithin(Now.AddSeconds(1), TimeSpan.FromSeconds(30)).ShouldBeFalse();
    }

    [Fact]
    public void Create_WithNonPositiveLifetime_Throws()
        => Should.Throw<ArgumentOutOfRangeException>(() => RefreshToken.Create(UserId, "hash", Now, TimeSpan.Zero));
}
