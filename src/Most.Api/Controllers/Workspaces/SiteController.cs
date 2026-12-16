using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Features.Workspaces.Site.Commands;
using Most.Application.Features.Workspaces.Site.Models;
using Most.Application.Features.Workspaces.Site.Queries;
using Most.Core.Enums;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Workspaces;

/// <summary>Settings of the workspace's blog (spec 006b). The domain is set by the operator only.</summary>
[ApiController]
[Route("api/workspaces/{workspaceId:guid}/site")]
public sealed class SiteController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresPermission(Area.Site, PermissionAction.View)]
    public Task<WorkspaceSiteDto> GetSite(CancellationToken ct)
        => sender.Send(new GetWorkspaceSite.Query(), ct);

    [HttpPut]
    [RequiresPermission(Area.Site, PermissionAction.Edit)]
    public async Task<IActionResult> UpdateSite(UpdateWorkspaceSite.Command command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }
}
