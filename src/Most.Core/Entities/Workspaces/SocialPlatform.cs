namespace Most.Core.Entities.Workspaces;

/// <summary>A social platform the blog may link to, with the domains its profile addresses use.</summary>
public sealed class SocialPlatform
{
    public static readonly SocialPlatform YouTube = new(nameof(YouTube), "youtube.com", "youtu.be");
    public static readonly SocialPlatform Instagram = new(nameof(Instagram), "instagram.com");
    public static readonly SocialPlatform Facebook = new(nameof(Facebook), "facebook.com", "fb.com");
    public static readonly SocialPlatform TikTok = new(nameof(TikTok), "tiktok.com");
    public static readonly SocialPlatform Pinterest = new(nameof(Pinterest), "pinterest.com", "pin.it");

    private readonly string[] _domains;

    private SocialPlatform(string name, params string[] domains)
    {
        Name = name;
        _domains = domains;
    }

    public string Name { get; }

    /// <summary>
    /// An absolute <c>https</c> address without credentials or a port, on one of the platform's domains or their
    /// subdomains (<c>www.</c>, <c>m.</c>, <c>pl.</c>). Anything else, <c>http</c> included, is refused.
    /// </summary>
    public bool IsValidLink(string url)
    {
        if (url.Length > WorkspaceSite.SocialLinkMaxLength
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || !uri.IsDefaultPort)
        {
            return false;
        }

        var host = uri.IdnHost.ToLowerInvariant();
        return _domains.Any(domain => host == domain || host.EndsWith("." + domain, StringComparison.Ordinal));
    }
}
