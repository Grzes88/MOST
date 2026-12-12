using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Core.Entities.Workspaces;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Site.Commands;

/// <summary>
/// Saves the site settings of the current workspace (all fields; the domain is the operator's) and asks for a
/// rebuild of the blog.
/// </summary>
public static class UpdateWorkspaceSite
{
    /// <param name="ContactEmail">Public: shown on the blog.</param>
    /// <param name="About">Markdown, shown on the "About" page of the blog.</param>
    /// <param name="PrivacyPolicy">Markdown, shown on the privacy policy page of the blog.</param>
    public sealed record Command(
        string DisplayName,
        string? Tagline,
        string AccentColor,
        string? ContactEmail,
        SiteSocialLinks? SocialLinks,
        string? About,
        string? PrivacyPolicy) : IRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.DisplayName)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(WorkspacesErrors.SiteNameRequired)
                .MaximumLength(WorkspaceSite.DisplayNameMaxLength).WithErrorCode(WorkspacesErrors.SiteNameTooLong);

            RuleFor(x => x.Tagline)
                .MaximumLength(WorkspaceSite.TaglineMaxLength).WithErrorCode(WorkspacesErrors.SiteTaglineTooLong);

            RuleFor(x => x.AccentColor)
                .Cascade(CascadeMode.Stop)
                .Must(color => WorkspaceSite.IsValidAccentColor(WorkspaceSite.NormalizeAccentColor(color)))
                .WithErrorCode(WorkspacesErrors.SiteAccentColorInvalid)
                .Must(color => WorkspaceSite.HasEnoughContrast(WorkspaceSite.NormalizeAccentColor(color)))
                .WithErrorCode(WorkspacesErrors.SiteAccentContrastTooLow);

            RuleFor(x => x.ContactEmail)
                .Cascade(CascadeMode.Stop)
                .MaximumLength(WorkspaceSite.ContactEmailMaxLength).WithErrorCode(WorkspacesErrors.SiteContactEmailInvalid)
                .EmailAddress().WithErrorCode(WorkspacesErrors.SiteContactEmailInvalid)
                .When(x => x.ContactEmail.IsSet());

            RuleFor(x => x.SocialLinks!.YouTube).Must(Link(SocialPlatform.YouTube))
                .WithErrorCode(WorkspacesErrors.SiteSocialLinkInvalid).When(x => x.SocialLinks is not null);
            RuleFor(x => x.SocialLinks!.Instagram).Must(Link(SocialPlatform.Instagram))
                .WithErrorCode(WorkspacesErrors.SiteSocialLinkInvalid).When(x => x.SocialLinks is not null);
            RuleFor(x => x.SocialLinks!.Facebook).Must(Link(SocialPlatform.Facebook))
                .WithErrorCode(WorkspacesErrors.SiteSocialLinkInvalid).When(x => x.SocialLinks is not null);
            RuleFor(x => x.SocialLinks!.TikTok).Must(Link(SocialPlatform.TikTok))
                .WithErrorCode(WorkspacesErrors.SiteSocialLinkInvalid).When(x => x.SocialLinks is not null);
            RuleFor(x => x.SocialLinks!.Pinterest).Must(Link(SocialPlatform.Pinterest))
                .WithErrorCode(WorkspacesErrors.SiteSocialLinkInvalid).When(x => x.SocialLinks is not null);

            RuleFor(x => x.About)
                .MaximumLength(WorkspaceSite.AboutMaxLength).WithErrorCode(WorkspacesErrors.SiteAboutTooLong);

            RuleFor(x => x.PrivacyPolicy)
                .MaximumLength(WorkspaceSite.PrivacyPolicyMaxLength).WithErrorCode(WorkspacesErrors.SitePrivacyPolicyTooLong);
        }

        private static Func<string?, bool> Link(SocialPlatform platform)
            => url => url.IsNotSet() || platform.IsValidLink(url.Trim());
    }

    internal sealed class Handler(
        IAppDbContext db,
        IExecutionContext context,
        ISiteRebuildTrigger rebuild,
        TimeProvider time) : IRequestHandler<Command>
    {
        public async Task Handle(Command command, CancellationToken ct)
        {
            var now = time.GetUtcNow();
            var site = await db.WorkspaceSites.FirstOrDefaultAsync(ct);
            if (site is null)
            {
                var workspace = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == context.Workspace.Id, ct)
                    ?? throw new NotFoundException<Workspace>(context.Workspace.Id);
                site = WorkspaceSite.Create(workspace.Id, workspace.Name, now);
                db.WorkspaceSites.Add(site);
            }

            site.Update(
                command.DisplayName,
                command.Tagline,
                command.AccentColor,
                command.ContactEmail,
                command.SocialLinks ?? SiteSocialLinks.None,
                command.About,
                command.PrivacyPolicy,
                now);
            await db.SaveChangesAsync(ct);

            await rebuild.RequestAsync(site.WorkspaceId, ct);
        }
    }
}
