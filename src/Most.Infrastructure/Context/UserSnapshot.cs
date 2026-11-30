namespace Most.Infrastructure.Context;

/// <summary>The user data the execution context needs, read from the database (not from token claims).</summary>
internal sealed record UserSnapshot(Guid Id, string DisplayName, bool IsOperator, string? PreferredLanguage);
