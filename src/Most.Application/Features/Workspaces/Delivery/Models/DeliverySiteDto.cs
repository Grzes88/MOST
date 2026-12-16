using Most.Core.Entities.Workspaces;

namespace Most.Application.Features.Workspaces.Delivery.Models;

/// <param name="Name">Display name of the blog (the workspace name until set).</param>
/// <param name="About">Markdown; the front renders it without raw HTML.</param>
/// <param name="PrivacyPolicy">Markdown; the front renders it without raw HTML.</param>
/// <param name="Domain">The blog's domain for canonical addresses and the sitemap, or null.</param>
/// <param name="Language">Language of the workspace's content (<c>pl</c>, <c>en</c>).</param>
/// <param name="NextPublishAt">Publication time of the nearest scheduled recipe (no title), or null.</param>
public sealed record DeliverySiteDto(
    string Name,
    string? Tagline,
    string AccentColor,
    string? ContactEmail,
    SiteSocialLinks SocialLinks,
    string? About,
    string? PrivacyPolicy,
    string? Domain,
    string Language,
    DateTimeOffset? NextPublishAt);
