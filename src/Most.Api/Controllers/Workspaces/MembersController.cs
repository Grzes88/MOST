using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Common;
using Most.Application.Features.Workspaces.Members.Commands;
using Most.Application.Features.Workspaces.Members.Models;
using Most.Application.Features.Workspaces.Members.Queries;
using Most.Core.Enums;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Workspaces;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/members")]
public sealed class MembersController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresPermission(Area.Members, PermissionAction.View)]
    public Task<PagedResult<MemberDto>> GetMembers([FromQuery] GetMembers.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpPost]
    [RequiresPermission(Area.Members, PermissionAction.Create)]
    public async Task<ActionResult<Guid>> AddMember(AddMember.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPut("{membershipId:guid}")]
    [RequiresPermission(Area.Members, PermissionAction.Edit)]
    public async Task<IActionResult> ChangeMemberRole(Guid membershipId, ChangeMemberRole.Command command, CancellationToken ct)
    {
        // The membership comes from the route, never from the body.
        await sender.Send(command with { MembershipId = membershipId }, ct);
        return NoContent();
    }

    [HttpDelete("{membershipId:guid}")]
    [RequiresPermission(Area.Members, PermissionAction.Delete)]
    public async Task<IActionResult> RemoveMember(Guid membershipId, CancellationToken ct)
    {
        await sender.Send(new RemoveMember.Command(membershipId), ct);
        return NoContent();
    }
}
