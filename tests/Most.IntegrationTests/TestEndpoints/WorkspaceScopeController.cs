using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Core.Exceptions;

namespace Most.IntegrationTests.TestEndpoints;

/// <summary>Test-only: shows the workspace scope the API built for a workspace route.</summary>
[ApiController]
[Route("api/workspaces/{workspaceId:guid}/test-scope")]
public sealed class WorkspaceScopeController(IExecutionContext context) : ControllerBase
{
    public sealed record ScopeDto(Guid Id, string Name, WorkspaceRole Role);

    [HttpGet]
    [Authorize]
    public ScopeDto Get() => new(context.Workspace.Id, context.Workspace.Name, context.Workspace.Role);

    /// <summary>Fails inside the workspace, to see which language the error is written in.</summary>
    [HttpGet("missing")]
    [Authorize]
    public string Missing() => throw new NotFoundException<ScopeDto>(Guid.Empty);
}
