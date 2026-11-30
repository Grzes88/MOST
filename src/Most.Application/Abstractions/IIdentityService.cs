namespace Most.Application.Abstractions;

/// <summary>Sign-in accounts (passwords, lockout), kept apart from the user profile.</summary>
public interface IIdentityService
{
    /// <summary>
    /// Checks the password and counts failed attempts towards the lockout. Returns the user id, or <c>null</c>
    /// for an unknown e-mail, a wrong password or a locked account — callers must not tell these apart.
    /// </summary>
    Task<Guid?> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken);
}
