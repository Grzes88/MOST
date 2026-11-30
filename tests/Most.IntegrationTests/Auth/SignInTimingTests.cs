using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Most.Infrastructure.Auth;

namespace Most.IntegrationTests.Auth;

/// <summary>
/// Rejected sign-ins must cost one password hash, like a real check, so timing does not reveal
/// whether the e-mail exists or the account is locked.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SignInTimingTests(MostApiFactory factory)
{
    [Fact]
    public async Task UnknownEmailAndLockedAccount_StillHashThePassword()
    {
        var ct = TestContext.Current.CancellationToken;
        var hasher = new CountingPasswordHasher();
        await using var counted = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IPasswordHasher<UserAccount>>(hasher)));
        using var client = counted.CreateHttpsClient();

        var user = await factory.CreateUserAsync(password: TestUsers.Password);

        for (var attempt = 0; attempt < AuthExtensions.MaxFailedSignInAttempts; attempt++)
        {
            using var failed = await SignInAsync(client, user.Email, "Wrong-Password-1", ct);
        }

        hasher.Verifications = 0;
        using (var locked = await SignInAsync(client, user.Email, TestUsers.Password, ct))
        {
            locked.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        hasher.Verifications.ShouldBe(1);

        hasher.Verifications = 0;
        using (var unknown = await SignInAsync(client, $"nobody-{Guid.NewGuid():N}@example.com", TestUsers.Password, ct))
        {
            unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        hasher.Verifications.ShouldBe(1);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string email, string password, CancellationToken ct)
        => client.PostAsJsonAsync(new Uri("/api/account/sign-in", UriKind.Relative), new { email, password }, ct);

    private sealed class CountingPasswordHasher : IPasswordHasher<UserAccount>
    {
        private readonly PasswordHasher<UserAccount> _inner = new();

        public int Verifications { get; set; }

        public string HashPassword(UserAccount user, string password) => _inner.HashPassword(user, password);

        public PasswordVerificationResult VerifyHashedPassword(UserAccount user, string hashedPassword, string providedPassword)
        {
            Verifications++;
            return _inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
