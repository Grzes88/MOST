using Microsoft.AspNetCore.Identity;

namespace Most.Infrastructure.Auth;

/// <summary>
/// Sign-in data of a <see cref="Core.Entities.Identity.User"/> (password hash, lockout), managed by ASP.NET Core Identity.
/// Shares the user's Id and references <c>identity.users</c> with a foreign key.
/// </summary>
public sealed class UserAccount : IdentityUser<Guid>;
