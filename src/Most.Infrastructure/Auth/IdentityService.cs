using Microsoft.AspNetCore.Identity;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Core.Entities.Identity;

namespace Most.Infrastructure.Auth;

internal sealed class IdentityService(UserManager<UserAccount> users, IPasswordHasher<UserAccount> hasher) : IIdentityService
{
    // Hashing a password for an unknown e-mail keeps the response time similar to a real check.
    private static readonly UserAccount DummyAccount = new() { UserName = "dummy" };
    private static string? _dummyHash;

    public async Task<Guid?> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (email.IsNotSet() || password.IsNotSet())
        {
            return null;
        }

        var account = await users.FindByEmailAsync(User.NormalizeEmail(email));
        if (account is null)
        {
            _dummyHash ??= hasher.HashPassword(DummyAccount, Guid.NewGuid().ToString());
            hasher.VerifyHashedPassword(DummyAccount, _dummyHash, password);
            return null;
        }

        if (await users.IsLockedOutAsync(account))
        {
            return null;
        }

        if (!await users.CheckPasswordAsync(account, password))
        {
            await users.AccessFailedAsync(account);
            return null;
        }

        await users.ResetAccessFailedCountAsync(account);
        return account.Id;
    }
}
