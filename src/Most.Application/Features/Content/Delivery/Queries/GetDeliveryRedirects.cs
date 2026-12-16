using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Content.Delivery.Models;
using Most.Core.Enums;
using Most.Core.Errors;

namespace Most.Application.Features.Content.Delivery.Queries;

/// <summary>
/// Current redirects of old slugs to items visible now (for the blog's 301 rules), ordered by the old slug.
/// Redirects to drafts and scheduled items are left out, like everywhere in Delivery.
/// </summary>
public static class GetDeliveryRedirects
{
    public sealed record Query(ContentType Type = ContentType.Recipe, int Page = 1, int PageSize = QueryableExtensions.MaxPageSize)
        : IRequest<PagedResult<DeliverySlugRedirectDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Type)
                .IsInEnum().WithErrorCode(ContentErrors.TypeInvalid);
            RuleFor(x => x.Page)
                .GreaterThan(0).WithErrorCode(CommonErrors.PageInvalid);
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, QueryableExtensions.MaxPageSize).WithErrorCode(CommonErrors.PageSizeInvalid);
        }
    }

    internal sealed class Handler(IAppDbContext db, TimeProvider time)
        : IRequestHandler<Query, PagedResult<DeliverySlugRedirectDto>>
    {
        public Task<PagedResult<DeliverySlugRedirectDto>> Handle(Query query, CancellationToken ct)
        {
            var now = time.GetUtcNow();
            var visible = db.ContentItems.Where(c => c.Type == query.Type
                && c.Status == ContentStatus.Published
                && c.PublishedAt <= now);

            return db.ContentSlugRedirects
                .AsNoTracking()
                .Where(r => r.Type == query.Type && visible.Any(c => c.Id == r.ContentItemId))
                .OrderBy(r => r.OldSlug)
                .ThenBy(r => r.Id)
                .ToPagedResultAsync(
                    r => new DeliverySlugRedirectDto(
                        r.OldSlug,
                        visible.Where(c => c.Id == r.ContentItemId).Select(c => c.Slug).First()),
                    query.Page,
                    query.PageSize,
                    ct);
        }
    }
}
