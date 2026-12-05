using Most.Core.Common;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Identity;

/// <summary>
/// A person with an account. Sign-in data (password, lockout) lives in Infrastructure under the same Id.
/// </summary>
public sealed class User
{
    public const int EmailMaxLength = 256;
    public const int DisplayNameMinLength = 2;
    public const int DisplayNameMaxLength = 80;
    public const int LanguageMaxLength = 10;

    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public bool IsOperator { get; private set; }
    public string? PreferredLanguage { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private User() { } // EF Core

    public static User Create(string email, string displayName, bool isOperator, DateTimeOffset now)
    {
        if (email.IsNotSet())
        {
            throw new DomainException(IdentityErrors.EmailRequired);
        }

        var name = displayName?.Trim() ?? string.Empty;
        if (name.Length is < DisplayNameMinLength or > DisplayNameMaxLength)
        {
            throw new DomainException(
                IdentityErrors.DisplayNameLength,
                new { MinLength = DisplayNameMinLength, MaxLength = DisplayNameMaxLength });
        }

        return new User
        {
            Id = Guid.CreateVersion7(),
            Email = NormalizeEmail(email),
            DisplayName = name,
            IsOperator = isOperator,
            CreatedAt = now
        };
    }

    /// <summary>Sets the language for texts shown to this user; <c>null</c> follows the browser.</summary>
    public void ChangePreferredLanguage(string? language)
    {
        PreferredLanguage = language.IsSet() ? language.Trim().ToLowerInvariant() : null;
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
