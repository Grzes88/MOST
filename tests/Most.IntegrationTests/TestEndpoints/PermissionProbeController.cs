using Microsoft.AspNetCore.Mvc;
using Most.Core.Enums;
using Most.Infrastructure.Auth;

namespace Most.IntegrationTests.TestEndpoints;

/// <summary>
/// Test-only actions guarded by permissions. Site.Publish is used by the "matrix change without restart" test,
/// so no other test depends on its value.
/// </summary>
[ApiController]
[Route("api/workspaces/{workspaceId:guid}/test-permission")]
public sealed class PermissionProbeController : ControllerBase
{
    [HttpDelete("members")]
    [RequiresPermission(Area.Members, PermissionAction.Delete)]
    public string MembersDelete() => "ok";

    [HttpGet("content")]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public string ContentView() => "ok";

    [HttpPost("site/publish")]
    [RequiresPermission(Area.Site, PermissionAction.Publish)]
    public string SitePublish() => "ok";
}
