namespace Most.Infrastructure.Auth;

public static class RateLimitPolicies
{
    /// <summary>Sign-in: strict (password guessing), 10 requests per minute per client IP by default.</summary>
    public const string SignIn = "SignIn";

    /// <summary>
    /// Token refresh: looser (60 per minute by default), since every open tab refreshes and a refresh
    /// rejected by the limit would otherwise look like an ended session.
    /// </summary>
    public const string Refresh = "Refresh";

    /// <summary>
    /// Password change: as strict as sign-in (it checks a password too), 10 requests per minute per client IP
    /// by default, with its own counter.
    /// </summary>
    public const string ChangePassword = "ChangePassword";

    /// <summary>
    /// Public Delivery API: 120 requests per minute per client IP by default, its own counter. Fronts render on
    /// their server; the build of the static blogs sends a build key and gets <see cref="DeliveryBuild"/>.
    /// </summary>
    public const string Delivery = "Delivery";

    /// <summary>
    /// Not a policy of its own: the Delivery partition of requests with a valid build key (<c>X-Most-Build-Key</c>),
    /// 1200 per minute by default, one counter for all of them. Options: <c>RateLimiting:DeliveryBuild</c>.
    /// </summary>
    public const string DeliveryBuild = "DeliveryBuild";

    public const int SignInDefaultLimit = 10;
    public const int RefreshDefaultLimit = 60;
    public const int ChangePasswordDefaultLimit = SignInDefaultLimit;
    public const int DeliveryDefaultLimit = 120;
    public const int DeliveryBuildDefaultLimit = 1200;
}
