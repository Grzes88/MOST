using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Most.Core.Entities.Identity;
using Most.Infrastructure.Auth;

namespace Most.UnitTests.Infrastructure;

public sealed class TokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly TokenService _service = new(
        Options.Create(new JwtOptions
        {
            Issuer = "most",
            Audience = "most-admin",
            SigningKey = "unit-test-signing-key-0123456789abcdef",
            AccessTokenLifetime = TimeSpan.FromMinutes(60),
            RefreshTokenLifetime = TimeSpan.FromDays(14)
        }),
        new FixedTimeProvider(Now));

    [Fact]
    public void AccessToken_IdentifiesUserOnly()
    {
        var user = User.Create("anna@example.com", "Anna", isOperator: true, Now);

        var accessToken = _service.CreateAccessToken(user);

        accessToken.ExpiresAt.ShouldBe(Now.AddMinutes(60));
        var jwt = new JsonWebToken(accessToken.Token);
        jwt.Subject.ShouldBe(user.Id.ToString());
        jwt.Issuer.ShouldBe("most");
        jwt.Audiences.ShouldBe(["most-admin"]);
        jwt.Claims.Select(c => c.Type).ShouldNotContain(type => type.Contains("operator", StringComparison.OrdinalIgnoreCase));
        jwt.Claims.Select(c => c.Type).ShouldNotContain("preferred_language");
    }

    [Fact]
    public void RefreshToken_IsRandomAndStoredOnlyAsHash()
    {
        var first = _service.CreateRefreshToken();
        var second = _service.CreateRefreshToken();

        first.Token.ShouldNotBe(second.Token);
        first.Hash.Length.ShouldBe(RefreshToken.TokenHashLength);
        first.Hash.ShouldNotContain(first.Token);
        first.ExpiresAt.ShouldBe(Now.AddDays(14));
        _service.HashRefreshToken(first.Token).ShouldBe(first.Hash);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
