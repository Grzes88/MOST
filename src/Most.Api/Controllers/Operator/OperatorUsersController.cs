using MediatR;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Features.Operator.Users.Commands;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Operator;

[ApiController]
[Route("api/operator/users")]
public sealed class OperatorUsersController(ISender sender) : ControllerBase
{
    [HttpPost]
    [RequiresOperator]
    public async Task<ActionResult<Guid>> CreateUser(CreateUser.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, id);
    }
}
