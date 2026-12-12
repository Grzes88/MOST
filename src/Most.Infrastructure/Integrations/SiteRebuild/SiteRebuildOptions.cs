using System.ComponentModel.DataAnnotations;
using Most.Core.Common;

namespace Most.Infrastructure.Integrations.SiteRebuild;

/// <summary>
/// Rebuild of the static blogs through GitHub Actions (<c>SiteRebuild</c> section, spec 006b). Without a token the
/// trigger does nothing (development, tests). The token is a secret (Key Vault <c>SiteRebuild--GitHubToken</c>):
/// fine-grained, only this repository, only "Actions: write", with an expiry date (docs/deploy.md).
/// </summary>
public sealed class SiteRebuildOptions
{
    public const string SectionName = "SiteRebuild";

    [Required(AllowEmptyStrings = false)]
    public string ApiBaseUrl { get; set; } = "https://api.github.com/";

    /// <summary><c>owner/name</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    [RegularExpression("^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$")]
    public string Repository { get; set; } = "Grzes88/MOST";

    [Required(AllowEmptyStrings = false)]
    [RegularExpression("^[A-Za-z0-9._-]+\\.ya?ml$")]
    public string Workflow { get; set; } = "blog.yml";

    /// <summary>Only released template code goes to production: the workflow runs on <c>master</c>.</summary>
    [Required(AllowEmptyStrings = false)]
    public string Ref { get; set; } = "master";

    public string? GitHubToken { get; set; }

    /// <summary>Changes made within this time give one rebuild.</summary>
    [Range(typeof(TimeSpan), "00:00:00", "01:00:00")]
    public TimeSpan Delay { get; set; } = TimeSpan.FromMinutes(2);

    public bool IsConfigured => GitHubToken.IsSet();
}
