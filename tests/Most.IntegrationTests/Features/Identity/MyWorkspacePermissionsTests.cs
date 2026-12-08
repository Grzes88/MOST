using System.Net;
using System.Net.Http.Json;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Identity;

[Collection(ApiCollection.Name)]
public sealed class MyWorkspacePermissionsTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(WorkspaceRole.Owner)]
    [InlineData(WorkspaceRole.Editor)]
    [InlineData(WorkspaceRole.Viewer)]
    public async Task Member_GetsRoleAndDefaultMatrixCells(WorkspaceRole role)
    {
        var user = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (user, role));
        using var client = factory.CreateClientFor(user);

        var mine = await client.GetFromJsonAsync<MyWorkspacePermissionsDto>(Uri(workspace.Id), TestJson.Options, Ct);

        mine!.WorkspaceId.ShouldBe(workspace.Id);
        mine.WorkspaceSlug.ShouldBe(workspace.Slug);
        mine.Role.ShouldBe(role);
        var expected = DefaultRolePermissions.All
            .Where(p => p.Role == role && p.IsAllowed && p.Area is not Area.Site)
            .Select(p => new GrantedPermissionDto(p.Area, p.Action));
        mine.Permissions.Where(p => p.Area is not Area.Site).ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public async Task Operator_GetsEverything_WithoutMembership()
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        var mine = await client.GetFromJsonAsync<MyWorkspacePermissionsDto>(Uri(workspace.Id), TestJson.Options, Ct);

        mine!.Role.ShouldBe(WorkspaceRole.Owner);
        mine.Permissions.Count.ShouldBe(Enum.GetValues<Area>().Length * Enum.GetValues<PermissionAction>().Length);
    }

    [Fact]
    public async Task NonMember_IsDenied()
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(await factory.CreateUserAsync());

        using var response = await client.GetAsync(Uri(workspace.Id), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct))!.Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
    }

    [Fact]
    public async Task Permissions_AreWrittenAsText()
    {
        var user = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (user, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(user);

        var json = await client.GetStringAsync(Uri(workspace.Id), Ct);

        json.ShouldContain("\"role\":\"Owner\"");
        json.ShouldContain("{\"area\":\"Members\",\"action\":\"View\"}");
    }

    private static Uri Uri(Guid workspaceId) => new($"/api/account/workspaces/{workspaceId}/permissions", UriKind.Relative);
}
