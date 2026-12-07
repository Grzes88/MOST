using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Common;
using Most.Application.Features.Content.Categories.Commands;
using Most.Application.Features.Content.Categories.Models;
using Most.Application.Features.Content.Categories.Queries;
using Most.Core.Enums;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Content;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/content-categories")]
public sealed class ContentCategoriesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<PagedResult<ContentCategoryDto>> GetContentCategories([FromQuery] GetContentCategories.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpGet("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<ContentCategoryDto> GetContentCategory(Guid id, CancellationToken ct)
        => sender.Send(new GetContentCategory.Query(id), ct);

    [HttpPost]
    [RequiresPermission(Area.Content, PermissionAction.Edit)]
    public async Task<ActionResult<Guid>> CreateContentCategory(CreateContentCategory.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return CreatedAtAction(nameof(GetContentCategory), new { workspaceId = RouteData.Values["workspaceId"], id }, id);
    }

    [HttpPut("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Edit)]
    public async Task<IActionResult> UpdateContentCategory(Guid id, UpdateContentCategory.Command command, CancellationToken ct)
    {
        await sender.Send(command with { Id = id }, ct);
        return NoContent();
    }

    [HttpPut("order")]
    [RequiresPermission(Area.Content, PermissionAction.Edit)]
    public async Task<IActionResult> ReorderContentCategories(ReorderContentCategories.Command command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Delete)]
    public async Task<IActionResult> DeleteContentCategory(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteContentCategory.Command(id), ct);
        return NoContent();
    }
}
