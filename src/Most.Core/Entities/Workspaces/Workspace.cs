using System.Text.RegularExpressions;
using Most.Core.Common;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Core.Entities.Workspaces;

/// <summary>A client of the operator. All of the client's data belongs to its workspace.</summary>
public sealed partial class Workspace
{
    public const int NameMinLength = 3;
    public const int NameMaxLength = 80;
    public const int SlugMaxLength = 80;
    public const int IndustryMaxLength = 80;
    public const int LanguageMaxLength = 10;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string? Industry { get; private set; }
    public string DefaultLanguage { get; private set; } = null!;
    public bool IsDemo { get; private set; }
    public bool IsSuspended { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Workspace() { } // EF Core

    public static Workspace Create(
        string name,
        string slug,
        string? industry,
        string defaultLanguage,
        bool isDemo,
        DateTimeOffset now)
    {
        if (defaultLanguage.IsNotSet())
        {
            throw new DomainException(WorkspacesErrors.DefaultLanguageInvalid);
        }

        var normalizedSlug = NormalizeSlug(slug);
        if (!IsValidSlug(normalizedSlug))
        {
            throw new DomainException(WorkspacesErrors.SlugInvalid);
        }

        if (WorkspaceReservedSlugs.Contains(normalizedSlug))
        {
            throw new DomainException(WorkspacesErrors.SlugReserved);
        }

        var workspace = new Workspace
        {
            Id = Guid.CreateVersion7(),
            Slug = normalizedSlug,
            DefaultLanguage = defaultLanguage.Trim().ToLowerInvariant(),
            IsDemo = isDemo,
            CreatedAt = now
        };
        workspace.Rename(name, industry);

        return workspace;
    }

    public void Rename(string name, string? industry)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is < NameMinLength or > NameMaxLength)
        {
            throw new DomainException(WorkspacesErrors.NameLength, new { MinLength = NameMinLength, MaxLength = NameMaxLength });
        }

        var trimmedIndustry = industry.IsSet() ? industry.Trim() : null;
        if (trimmedIndustry is { Length: > IndustryMaxLength })
        {
            throw new DomainException(WorkspacesErrors.IndustryTooLong, new { MaxLength = IndustryMaxLength });
        }

        Name = trimmed;
        Industry = trimmedIndustry;
    }

    /// <summary>The language for texts without a browser behind them (e-mails, reports, background jobs).</summary>
    public void ChangeDefaultLanguage(string language)
    {
        if (language.IsNotSet())
        {
            throw new DomainException(WorkspacesErrors.DefaultLanguageInvalid);
        }

        DefaultLanguage = language.Trim().ToLowerInvariant();
    }

    /// <summary>Members lose access until <see cref="Resume"/>; the operator keeps it. Idempotent.</summary>
    public void Suspend() => IsSuspended = true;

    public void Resume() => IsSuspended = false;

    public static string NormalizeSlug(string slug) => slug?.Trim().ToLowerInvariant() ?? string.Empty;

    /// <summary>a–z, 0–9 and single hyphens between them, e.g. <c>moja-kuchnia</c>.</summary>
    public static bool IsValidSlug(string slug)
        => slug.Length is > 0 and <= SlugMaxLength && SlugPattern().IsMatch(slug);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
