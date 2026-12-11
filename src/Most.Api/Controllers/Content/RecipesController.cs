using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Most.Application.Common;
using Most.Application.Features.Content.Recipes.Commands;
using Most.Application.Features.Content.Recipes.Models;
using Most.Application.Features.Content.Recipes.Queries;
using Most.Core.Enums;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Content;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/recipes")]
public sealed class RecipesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<PagedResult<RecipeListItemDto>> GetRecipes([FromQuery] GetRecipes.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpGet("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<RecipeDto> GetRecipe(Guid id, CancellationToken ct)
        => sender.Send(new GetRecipe.Query(id), ct);

    /// <summary>The recipe at a panel address; an old slug of a published recipe finds it too (see the returned slug).</summary>
    [HttpGet("by-slug/{slug}")]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<RecipeDto> GetRecipeBySlug(string slug, CancellationToken ct)
        => sender.Send(new GetRecipeBySlug.Query(slug), ct);

    [HttpPost]
    [RequiresPermission(Area.Content, PermissionAction.Create)]
    public async Task<ActionResult<Guid>> CreateRecipe(CreateRecipe.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return CreatedAtAction(nameof(GetRecipe), new { workspaceId = RouteData.Values["workspaceId"], id }, id);
    }

    /// <remarks>A published recipe also needs <c>Content.Publish</c> (checked by the handler).</remarks>
    [HttpPut("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Edit)]
    public async Task<IActionResult> UpdateRecipe(Guid id, UpdateRecipe.Command command, CancellationToken ct)
    {
        // The recipe comes from the route, never from the body.
        await sender.Send(command with { Id = id }, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/publish")]
    [RequiresPermission(Area.Content, PermissionAction.Publish)]
    public async Task<IActionResult> PublishRecipe(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] PublishRecipe.Command? command,
        CancellationToken ct)
    {
        // No body (or no publishAt) publishes now.
        await sender.Send(new PublishRecipe.Command(id, command?.PublishAt), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/unpublish")]
    [RequiresPermission(Area.Content, PermissionAction.Publish)]
    public async Task<IActionResult> UnpublishRecipe(Guid id, CancellationToken ct)
    {
        await sender.Send(new UnpublishRecipe.Command(id), ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Delete)]
    public async Task<IActionResult> DeleteRecipe(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteRecipe.Command(id), ct);
        return NoContent();
    }
}
