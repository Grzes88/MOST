using System.Linq.Expressions;
using Most.Core.Entities.Workspaces;

namespace Most.Application.Features.Workspaces.Site.Models;

/// <param name="Domain">Set by the operator; read-only for the workspace.</param>
public sealed record WorkspaceSiteDto(
    string DisplayName,
    string? Tagline,
    string AccentColor,
    string? ContactEmail,
    SiteSocialLinks SocialLinks,
    string? About,
    string? PrivacyPolicy,
    string? Domain)
{
    public static Expression<Func<WorkspaceSite, WorkspaceSiteDto>> AsDto =>
        s => new WorkspaceSiteDto(
            s.DisplayName,
            s.Tagline,
            s.AccentColor,
            s.ContactEmail,
            new SiteSocialLinks(s.YouTubeUrl, s.InstagramUrl, s.FacebookUrl, s.TikTokUrl, s.PinterestUrl),
            s.About,
            s.PrivacyPolicy,
            s.Domain);

    /// <summary>A workspace that has not saved its site settings yet.</summary>
    public static WorkspaceSiteDto Default(string workspaceName)
        => new(workspaceName, null, WorkspaceSite.DefaultAccentColor, null, SiteSocialLinks.None, null, null, null);
}
