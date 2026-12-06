using Most.Application.Abstractions;
using Most.Core.Entities.Content;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content.Recipes;

/// <summary>
/// Changing a published (or scheduled) recipe changes the live page, so on top of <c>Content.Edit</c> from the
/// controller it needs <c>Content.Publish</c>. Checked in the handler because it depends on the recipe's state.
/// </summary>
internal static class PublishedRecipeGuard
{
    public static void EnsureCanEdit(IExecutionContext context, ContentItem recipe)
    {
        if (recipe.Status == ContentStatus.Published && !context.Can(Area.Content, PermissionAction.Publish))
        {
            throw new ForbiddenException(ContentErrors.PublishedEditRequiresPublish);
        }
    }
}
