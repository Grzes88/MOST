using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Common;
using Most.Application.Features.Operator.Users.Commands;
using Most.Application.Features.Operator.Users.Models;
using Most.Application.Features.Operator.Users.Queries;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Operator;

[ApiController]
[Route("api/operator/users")]
public sealed class OperatorUsersController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresOperator]
    public Task<PagedResult<UserListItemDto>> GetUsers([FromQuery] GetUsers.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpPost]
    [RequiresOperator]
    public async Task<ActionResult<Guid>> CreateUser(CreateUser.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, id);
    }
}
