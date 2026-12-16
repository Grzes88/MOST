using System.Globalization;
using System.Text.RegularExpressions;
using Most.Core.Common;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Workspaces;

/// <summary>
/// Settings of the workspace's public site (the blog, spec 006b), one per workspace. A workspace without a row
/// uses <see cref="DefaultAccentColor"/> and its own name; everything else is empty. The domain is set only by
/// the operator (<see cref="ChangeDomain"/>) and is unique across all workspaces.
/// </summary>
public sealed partial class WorkspaceSite : IWorkspaceOwned
{
    public const int DisplayNameMaxLength = 80;
    public const int TaglineMaxLength = 160;
    public const int AccentColorLength = 7;
    public const int ContactEmailMaxLength = 254;
    public const int SocialLinkMaxLength = 300;
    public const int AboutMaxLength = 20_000;
    public const int PrivacyPolicyMaxLength = 40_000;
    public const int DomainMaxLength = 253;

    /// <summary>Text on the accent color (buttons, links) is white: WCAG AA for normal text.</summary>
    public const double MinAccentContrast = 4.5;

    /// <summary>The blog template's accent (Rondelek); contrast with white about 5.2:1.</summary>
    public const string DefaultAccentColor = "#C2410C";

    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public string DisplayName { get; private set; } = null!;
    public string? Tagline { get; private set; }
    public string AccentColor { get; private set; } = null!;
    public string? ContactEmail { get; private set; }
    public string? YouTubeUrl { get; private set; }
    public string? InstagramUrl { get; private set; }
    public string? FacebookUrl { get; private set; }
    public string? TikTokUrl { get; private set; }
    public string? PinterestUrl { get; private set; }
    public string? About { get; private set; }
    public string? PrivacyPolicy { get; private set; }
    public string? Domain { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public SiteSocialLinks SocialLinks => new(YouTubeUrl, InstagramUrl, FacebookUrl, TikTokUrl, PinterestUrl);

    private WorkspaceSite() { } // EF Core

    /// <summary>The default settings of a workspace, saved on its first change.</summary>
    public static WorkspaceSite Create(Guid workspaceId, string workspaceName, DateTimeOffset now)
        => new()
        {
            Id = Guid.CreateVersion7(),
            WorkspaceId = workspaceId,
            DisplayName = workspaceName.Trim(),
            AccentColor = DefaultAccentColor,
            UpdatedAt = now
        };

    /// <summary>Everything the workspace edits itself; the domain is not part of it.</summary>
    public void Update(
        string displayName,
        string? tagline,
        string accentColor,
        string? contactEmail,
        SiteSocialLinks socialLinks,
        string? about,
        string? privacyPolicy,
        DateTimeOffset now)
    {
        var name = displayName?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw new DomainException(WorkspacesErrors.SiteNameRequired);
        }

        if (name.Length > DisplayNameMaxLength)
        {
            throw new DomainException(WorkspacesErrors.SiteNameTooLong, new { MaxLength = DisplayNameMaxLength });
        }

        var trimmedTagline = Optional(tagline);
        if (trimmedTagline is { Length: > TaglineMaxLength })
        {
            throw new DomainException(WorkspacesErrors.SiteTaglineTooLong, new { MaxLength = TaglineMaxLength });
        }

        var color = NormalizeAccentColor(accentColor);
        if (!IsValidAccentColor(color))
        {
            throw new DomainException(WorkspacesErrors.SiteAccentColorInvalid);
        }

        if (!HasEnoughContrast(color))
        {
            throw new DomainException(WorkspacesErrors.SiteAccentContrastTooLow, new { MinContrast = MinAccentContrast });
        }

        var email = Optional(contactEmail);
        if (email is { Length: > ContactEmailMaxLength })
        {
            throw new DomainException(WorkspacesErrors.SiteContactEmailInvalid);
        }

        var aboutText = Optional(about);
        if (aboutText is { Length: > AboutMaxLength })
        {
            throw new DomainException(WorkspacesErrors.SiteAboutTooLong, new { MaxLength = AboutMaxLength });
        }

        var privacy = Optional(privacyPolicy);
        if (privacy is { Length: > PrivacyPolicyMaxLength })
        {
            throw new DomainException(WorkspacesErrors.SitePrivacyPolicyTooLong, new { MaxLength = PrivacyPolicyMaxLength });
        }

        DisplayName = name;
        Tagline = trimmedTagline;
        AccentColor = color;
        ContactEmail = email;
        YouTubeUrl = SocialLink(SocialPlatform.YouTube, socialLinks.YouTube);
        InstagramUrl = SocialLink(SocialPlatform.Instagram, socialLinks.Instagram);
        FacebookUrl = SocialLink(SocialPlatform.Facebook, socialLinks.Facebook);
        TikTokUrl = SocialLink(SocialPlatform.TikTok, socialLinks.TikTok);
        PinterestUrl = SocialLink(SocialPlatform.Pinterest, socialLinks.Pinterest);
        About = aboutText;
        PrivacyPolicy = privacy;
        UpdatedAt = now;
    }

    /// <summary>Operator only. Empty removes the domain. Uniqueness across workspaces is checked by the handler.</summary>
    public void ChangeDomain(string? domain, DateTimeOffset now)
    {
        var normalized = NormalizeDomain(domain);
        if (normalized is not null && !IsValidDomain(normalized))
        {
            throw new DomainException(WorkspacesErrors.SiteDomainInvalid);
        }

        Domain = normalized;
        UpdatedAt = now;
    }

    public static string NormalizeAccentColor(string? color) => color?.Trim().ToUpperInvariant() ?? string.Empty;

    /// <summary><c>#RRGGBB</c>.</summary>
    public static bool IsValidAccentColor(string color) => AccentColorPattern().IsMatch(color);

    /// <summary>WCAG contrast ratio between the color and white (1–21); the color must be valid.</summary>
    public static double ContrastWithWhite(string color)
    {
        var luminance = 0.2126 * Channel(color, 1) + 0.7152 * Channel(color, 3) + 0.0722 * Channel(color, 5);
        return 1.05 / (luminance + 0.05);
    }

    public static bool HasEnoughContrast(string color)
        => IsValidAccentColor(color) && ContrastWithWhite(color) >= MinAccentContrast;

    public static string? NormalizeDomain(string? domain)
        => domain.IsSet() ? domain.Trim().TrimEnd('.').ToLowerInvariant() : null;

    /// <summary>A host name such as <c>rondelek.goodpages.eu</c>: at least two labels, no scheme, path or port.</summary>
    public static bool IsValidDomain(string domain) => domain.Length <= DomainMaxLength && DomainPattern().IsMatch(domain);

    private static double Channel(string color, int start)
    {
        var value = int.Parse(color.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static string? Optional(string? value) => value.IsSet() ? value.Trim() : null;

    private static string? SocialLink(SocialPlatform platform, string? url)
    {
        var link = Optional(url);
        if (link is not null && !platform.IsValidLink(link))
        {
            throw new DomainException(WorkspacesErrors.SiteSocialLinkInvalid, new { Platform = platform.Name });
        }

        return link;
    }

    [GeneratedRegex("^#[0-9A-F]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex AccentColorPattern();

    [GeneratedRegex("^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\.)+[a-z][a-z0-9-]{0,61}[a-z0-9]$", RegexOptions.CultureInvariant)]
    private static partial Regex DomainPattern();
}
