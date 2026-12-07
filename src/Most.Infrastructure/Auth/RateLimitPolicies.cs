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
    /// their server, so in spec 006 the front's server needs its own key or limit (docs/api/delivery.md).
    /// </summary>
    public const string Delivery = "Delivery";

    public const int SignInDefaultLimit = 10;
    public const int RefreshDefaultLimit = 60;
    public const int ChangePasswordDefaultLimit = SignInDefaultLimit;
    public const int DeliveryDefaultLimit = 120;
}
