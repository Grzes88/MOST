using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Most.Application.Features.Identity.Account.Commands;
using Most.Application.Features.Identity.Account.Models;
using Most.Application.Features.Identity.Account.Queries;
using Most.Infrastructure.Auth;

namespace Most.Api.Controllers.Identity;

[ApiController]
[Route("api/account")]
public sealed class AccountController(ISender sender) : ControllerBase
{
    [HttpPost("sign-in")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.SignIn)]
    public async Task<AccessTokenDto> SignIn(SignIn.Command command, CancellationToken ct)
    {
        var session = await sender.Send(command, ct);
        RefreshTokenCookie.Append(Response, session.RefreshToken);
        return AccessTokenDto.From(session.AccessToken);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    public async Task<AccessTokenDto> Refresh(CancellationToken ct)
    {
        var session = await sender.Send(new RefreshSession.Command(RefreshTokenCookie.Read(Request)), ct);
        RefreshTokenCookie.Append(Response, session.RefreshToken);
        return AccessTokenDto.From(session.AccessToken);
    }

    [HttpPost("sign-out")]
    [Authorize]
    public async Task<IActionResult> SignOutAccount(CancellationToken ct)
    {
        await sender.Send(new SignOut.Command(RefreshTokenCookie.Read(Request)), ct);
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    /// <summary>
    /// Changes the password, ends all other sessions and returns a new access token and refresh cookie
    /// for this one.
    /// </summary>
    [HttpPost("password")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.ChangePassword)]
    public async Task<AccessTokenDto> ChangePassword(ChangePassword.Command command, CancellationToken ct)
    {
        var session = await sender.Send(command with { RefreshToken = RefreshTokenCookie.Read(Request) }, ct);
        RefreshTokenCookie.Append(Response, session.RefreshToken);
        return AccessTokenDto.From(session.AccessToken);
    }

    [HttpGet("me")]
    [Authorize]
    public Task<MeDto> GetMe(CancellationToken ct)
        => sender.Send(new GetMe.Query(), ct);

    /// <summary>
    /// The route has {workspaceId}, so the workspace middleware checks membership first (403 for others).
    /// </summary>
    [HttpGet("workspaces/{workspaceId:guid}/permissions")]
    [Authorize]
    public Task<MyWorkspacePermissionsDto> GetMyWorkspacePermissions(CancellationToken ct)
        => sender.Send(new GetMyWorkspacePermissions.Query(), ct);

    [HttpPut("preferences")]
    [Authorize]
    public async Task<IActionResult> UpdatePreferences(UpdatePreferences.Command command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }
}
