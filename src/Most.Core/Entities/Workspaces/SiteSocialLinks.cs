namespace Most.Core.Entities.Workspaces;

/// <summary>Optional profiles of the blog on social platforms: https addresses on each platform's own domains.</summary>
public sealed record SiteSocialLinks(
    string? YouTube = null,
    string? Instagram = null,
    string? Facebook = null,
    string? TikTok = null,
    string? Pinterest = null)
{
    public static SiteSocialLinks None { get; } = new();
}
