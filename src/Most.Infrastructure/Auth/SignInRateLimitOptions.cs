using System.ComponentModel.DataAnnotations;

namespace Most.Infrastructure.Auth;

public sealed class SignInRateLimitOptions
{
    public const string SectionName = "RateLimiting:SignIn";

    [Range(1, 10_000)]
    public int PermitLimit { get; init; } = 10;

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(1);
}
