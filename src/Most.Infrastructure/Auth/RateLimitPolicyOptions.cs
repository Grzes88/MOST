using System.ComponentModel.DataAnnotations;

namespace Most.Infrastructure.Auth;

/// <summary>
/// A fixed-window limit per client IP, one named instance per policy in <see cref="RateLimitPolicies"/>,
/// bound from <c>RateLimiting:&lt;Policy&gt;</c> (e.g. <c>RateLimiting:SignIn:PermitLimit</c>).
/// </summary>
public sealed class RateLimitPolicyOptions
{
    public const string SectionPrefix = "RateLimiting";

    [Range(1, 10_000)]
    public int PermitLimit { get; set; } = 10;

    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}
