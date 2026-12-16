using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Workspaces.Delivery.Models;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.Application.Features.Workspaces.Delivery.Queries;

/// <summary>Public settings of the workspace's blog; defaults when the workspace has not saved any.</summary>
public static class GetDeliverySite
{
    public sealed record Query : IRequest<DeliverySiteDto>;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time)
        : IRequestHandler<Query, DeliverySiteDto>
    {
        public async Task<DeliverySiteDto> Handle(Query query, CancellationToken ct)
        {
            var now = time.GetUtcNow();

            // The workspace was resolved (and found public) by the Delivery middleware.
            var workspace = await db.Workspaces
                .AsNoTracking()
                .Where(w => w.Id == context.Workspace.Id)
                .Select(w => new { w.Name, w.DefaultLanguage })
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException<Workspace>(context.Workspace.Id);

            var site = await db.WorkspaceSites.AsNoTracking().FirstOrDefaultAsync(ct)
                ?? WorkspaceSite.Create(context.Workspace.Id, workspace.Name, now);

            var nextPublishAt = await db.ContentItems
                .Where(c => c.Type == ContentType.Recipe && c.Status == ContentStatus.Published && c.PublishedAt > now)
                .OrderBy(c => c.PublishedAt)
                .Select(c => c.PublishedAt)
                .FirstOrDefaultAsync(ct);

            return new DeliverySiteDto(
                site.DisplayName,
                site.Tagline,
                site.AccentColor,
                site.ContactEmail,
                site.SocialLinks,
                site.About,
                site.PrivacyPolicy,
                site.Domain,
                workspace.DefaultLanguage,
                nextPublishAt);
        }
    }
}
