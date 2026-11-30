using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Features.Operator.Permissions.Commands;
using Most.Application.Features.Operator.Permissions.Models;
using Most.Application.Features.Operator.Permissions.Queries;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Operator;

[ApiController]
[Route("api/operator/role-permissions")]
public sealed class OperatorRolePermissionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresOperator]
    public Task<IReadOnlyList<RolePermissionDto>> GetRolePermissions(CancellationToken ct)
        => sender.Send(new GetRolePermissions.Query(), ct);

    [HttpPut]
    [RequiresOperator]
    public async Task<IActionResult> UpdateRolePermissions(UpdateRolePermissions.Command command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }
}
