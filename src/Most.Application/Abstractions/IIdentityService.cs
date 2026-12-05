namespace Most.Application.Abstractions;

/// <summary>Sign-in accounts (passwords, lockout), kept apart from the user profile.</summary>
public interface IIdentityService
{
    /// <summary>
    /// Checks the password and counts failed attempts towards the lockout. Returns the user id, or <c>null</c>
    /// for an unknown e-mail, a wrong password or a locked account — callers must not tell these apart.
    /// </summary>
    Task<Guid?> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>
    /// Changes the password after checking the current one. A wrong current password counts towards the lockout
    /// like a failed sign-in, and a locked account is rejected even with the right one (same error code).
    /// Throws <c>DomainException</c>: <c>identity.current_password_invalid</c> or <c>identity.password_invalid</c>
    /// (new password rejected by the password policy). Does not touch sessions (refresh tokens).
    /// </summary>
    Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the user profile and its sign-in account in one transaction (both or neither).
    /// Throws <c>ConflictException</c> for a taken e-mail and <c>DomainException</c> for a rejected password.
    /// </summary>
    Task<Guid> CreateUserAsync(
        string email,
        string displayName,
        string password,
        bool isOperator,
        CancellationToken cancellationToken);
}
