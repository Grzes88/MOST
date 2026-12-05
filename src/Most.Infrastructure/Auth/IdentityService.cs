using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Core.Entities.Identity;
using Most.Core.Errors;
using Most.Core.Exceptions;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Auth;

internal sealed class IdentityService(
    MostDbContext db,
    UserManager<UserAccount> accounts,
    IPasswordHasher<UserAccount> hasher,
    TimeProvider time) : IIdentityService
{
    // Every rejected sign-in hashes the password once, like a real check, so the response time
    // does not reveal whether the e-mail exists or the account is locked.
    private static readonly UserAccount DummyAccount = new() { UserName = "dummy" };
    private static string? _dummyHash;

    public async Task<Guid?> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (email.IsNotSet() || password.IsNotSet())
        {
            return null;
        }

        var account = await accounts.FindByEmailAsync(User.NormalizeEmail(email));
        if (account is null)
        {
            HashWithoutChecking(password);
            return null;
        }

        if (await accounts.IsLockedOutAsync(account))
        {
            // The result is ignored: a locked account is rejected even with the right password.
            HashWithoutChecking(password);
            return null;
        }

        if (!await accounts.CheckPasswordAsync(account, password))
        {
            await accounts.AccessFailedAsync(account);
            return null;
        }

        await accounts.ResetAccessFailedCountAsync(account);
        return account.Id;
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var account = await accounts.FindByIdAsync(userId.ToString());
        if (account is null)
        {
            HashWithoutChecking(currentPassword);
            throw new DomainException(IdentityErrors.CurrentPasswordInvalid);
        }

        // The same rules as sign-in: this path must not become a way around the lockout.
        if (await accounts.IsLockedOutAsync(account))
        {
            HashWithoutChecking(currentPassword);
            throw new DomainException(IdentityErrors.CurrentPasswordInvalid);
        }

        if (!await accounts.CheckPasswordAsync(account, currentPassword))
        {
            await accounts.AccessFailedAsync(account);
            throw new DomainException(IdentityErrors.CurrentPasswordInvalid);
        }

        await accounts.ResetAccessFailedCountAsync(account);

        // Validates the new password with the Identity password policy and renews the security stamp.
        var result = await accounts.ChangePasswordAsync(account, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            throw result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
                ? new DomainException(IdentityErrors.CurrentPasswordInvalid)
                : new DomainException(IdentityErrors.PasswordInvalid, new { accounts.Options.Password.RequiredLength });
        }
    }

    public async Task<Guid> CreateUserAsync(
        string email,
        string displayName,
        string password,
        bool isOperator,
        CancellationToken cancellationToken)
    {
        var user = User.Create(email, displayName, isOperator, time.GetUtcNow());
        var users = ((IAppDbContext)db).Users;

        if (await users.AnyAsync(u => u.Email == user.Email, cancellationToken))
        {
            throw new ConflictException(IdentityErrors.EmailTaken);
        }

        // The account references the user with a foreign key; both are written or neither.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        var account = new UserAccount { Id = user.Id, UserName = user.Email, Email = user.Email };
        var result = await accounts.CreateAsync(account, password);
        if (!result.Succeeded)
        {
            db.ChangeTracker.Clear();
            throw ToException(result.Errors, accounts.Options.Password.RequiredLength);
        }

        await transaction.CommitAsync(cancellationToken);
        return user.Id;
    }

    private void HashWithoutChecking(string password)
    {
        _dummyHash ??= hasher.HashPassword(DummyAccount, Guid.NewGuid().ToString());
        hasher.VerifyHashedPassword(DummyAccount, _dummyHash, password);
    }

    private static CustomException ToException(IEnumerable<IdentityError> errors, int requiredLength)
    {
        var codes = errors.Select(e => e.Code).ToList();

        if (codes.Exists(c => c is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            return new ConflictException(IdentityErrors.EmailTaken);
        }

        if (codes.Exists(c => c is nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName)))
        {
            return new DomainException(IdentityErrors.EmailInvalid);
        }

        return new DomainException(IdentityErrors.PasswordInvalid, new { RequiredLength = requiredLength });
    }
}
