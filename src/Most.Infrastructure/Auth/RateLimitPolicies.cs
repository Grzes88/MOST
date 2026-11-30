namespace Most.Infrastructure.Auth;

public static class RateLimitPolicies
{
    /// <summary>Sign-in and refresh: a fixed number of requests per client IP and time window.</summary>
    public const string SignIn = "sign-in";
}
