using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.TestEndpoints;

namespace Most.IntegrationTests.Workspaces;

[Collection(ApiCollection.Name)]
public sealed class WorkspaceContextTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(WorkspaceRole.Owner)]
    [InlineData(WorkspaceRole.Editor)]
    [InlineData(WorkspaceRole.Viewer)]
    public async Task Member_GetsScopeWithOwnRole(WorkspaceRole role)
    {
        var user = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (user, role));
        using var client = factory.CreateClientFor(user);

        var scope = await client.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct);

        scope.ShouldBe(new WorkspaceScopeController.ScopeDto(workspace.Id, workspace.Name, role));
    }

    [Fact]
    public async Task NonMember_IsDenied()
    {
        var owner = await factory.CreateUserAsync();
        var outsider = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(outsider);

        using var response = await client.GetAsync(ScopeUri(workspace.Id), Ct);

        (await ErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
    }

    [Fact]
    public async Task MissingWorkspace_IsDeniedForUser_AndNotFoundForOperator()
    {
        var missing = Guid.CreateVersion7();
        using var user = factory.CreateClientFor(await factory.CreateUserAsync());
        using var @operator = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        using var forUser = await user.GetAsync(ScopeUri(missing), Ct);
        using var forOperator = await @operator.GetAsync(ScopeUri(missing), Ct);

        (await ErrorAsync(forUser, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
        (await ErrorAsync(forOperator, HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
    }

    [Fact]
    public async Task SuspendedWorkspace_BlocksMembers_ButNotOperator()
    {
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(suspended: true, members: (member, WorkspaceRole.Owner));
        using var memberClient = factory.CreateClientFor(member);
        using var operatorClient = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        using var forMember = await memberClient.GetAsync(ScopeUri(workspace.Id), Ct);
        var forOperator = await operatorClient.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct);

        (await ErrorAsync(forMember, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceSuspended);
        forOperator!.Role.ShouldBe(WorkspaceRole.Owner);
    }

    [Fact]
    public async Task Anonymous_IsUnauthorized()
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ScopeUri(workspace.Id), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OperatorLosingFlag_LosesAccessToWorkspacesWithoutMembership_Immediately()
    {
        var @operator = await factory.CreateUserAsync(isOperator: true);
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(@operator);
        (await client.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct))!.Role.ShouldBe(WorkspaceRole.Owner);

        // The flag is removed (the user cache is invalidated as a real change would do); workspace data stays cached.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IAppDbContext>().Users
                .Where(u => u.Id == @operator.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsOperator, false), Ct);
            scope.ServiceProvider.GetRequiredService<IUserContextCache>().Invalidate(@operator.Id);
        }

        using var response = await client.GetAsync(ScopeUri(workspace.Id), Ct);

        (await ErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
    }

    [Fact]
    public async Task WorkspaceCache_IsUsed_AndInvalidationAppliesSuspensionAtOnce()
    {
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (member, WorkspaceRole.Editor));
        using var client = factory.CreateClientFor(member);
        (await client.GetAsync(ScopeUri(workspace.Id), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await factory.SetSuspendedAsync(workspace.Id, suspended: true);

        // Changed behind the cache's back: still served from cache.
        (await client.GetAsync(ScopeUri(workspace.Id), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await factory.InvalidateWorkspaceAsync(workspace.Id);

        using var response = await client.GetAsync(ScopeUri(workspace.Id), Ct);
        (await ErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceSuspended);
    }

    [Fact]
    public async Task MembershipInvalidation_AppliesNewRole()
    {
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (member, WorkspaceRole.Viewer));
        using var client = factory.CreateClientFor(member);
        (await client.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct))!.Role.ShouldBe(WorkspaceRole.Viewer);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var membership = await db.WorkspaceMemberships.SingleAsync(m => m.WorkspaceId == workspace.Id && m.UserId == member.Id, Ct);
            membership.ChangeRole(WorkspaceRole.Editor, ownersInWorkspace: 1);
            await db.SaveChangesAsync(Ct);
            scope.ServiceProvider.GetRequiredService<IWorkspaceAccessCache>().InvalidateMembership(workspace.Id, member.Id);
        }

        (await client.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct))!.Role.ShouldBe(WorkspaceRole.Editor);
    }

    [Fact]
    public async Task NewMembership_WorksWithoutInvalidation()
    {
        // Denials are not cached, so adding a member needs no cache call.
        var user = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(user);
        (await client.GetAsync(ScopeUri(workspace.Id), Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            db.WorkspaceMemberships.Add(WorkspaceMembership.Create(workspace.Id, user.Id, WorkspaceRole.Viewer, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(Ct);
        }

        (await client.GetAsync(ScopeUri(workspace.Id), Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Uri ScopeUri(Guid workspaceId) => new($"/api/workspaces/{workspaceId}/test-scope", UriKind.Relative);

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
