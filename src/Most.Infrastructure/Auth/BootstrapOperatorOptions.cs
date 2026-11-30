namespace Most.Infrastructure.Auth;

/// <summary>
/// The first operator, created at startup when the database has no operator yet.
/// Values only from user-secrets or environment variables (<c>Bootstrap__Operator__Password</c>).
/// </summary>
public sealed class BootstrapOperatorOptions
{
    public const string SectionName = "Bootstrap:Operator";

    public string? Email { get; init; }

    public string? DisplayName { get; init; }

    public string? Password { get; init; }
}
