using System.Linq.Expressions;
using Most.Core.Entities.Content;
using Most.Core.Enums;

namespace Most.Application.Features.Content.Categories.Models;

public sealed record ContentCategoryDto(Guid Id, ContentType Type, string Name, string Slug, int SortOrder)
{
    public static Expression<Func<ContentCategory, ContentCategoryDto>> AsDto =>
        c => new ContentCategoryDto(c.Id, c.Type, c.Name, c.Slug, c.SortOrder);
}
