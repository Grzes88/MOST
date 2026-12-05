namespace Most.Infrastructure.Hosting;

/// <summary>
/// Origins allowed to call the API from a browser with credentials (the admin panel on its own host),
/// bound from <c>Cors</c>. Empty: CORS is off and only same-origin calls work (local development uses the Vite proxy).
/// </summary>
public sealed class PanelCorsOptions
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; init; } = [];
}
