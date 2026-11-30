using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Workspaces;

/// <summary>
/// The Owner role is managed only by owners (and the operator), whatever the permission matrix says.
/// The editor here gets Members.Create/Edit/Delete in the matrix for the duration of the test.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class OwnerRoleTests(MostApiFactory factory) : IAsyncLifetime
{
    private static readonly Uri Matrix = new("/api/operator/role-permissions", UriKind.Relative);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient _operator = null!;

    public async ValueTask InitializeAsync()
    {
        _operator = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));
        (await SetEditorMembersPermissionsAsync(allowed: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    public async ValueTask DisposeAsync()
    {
        // Back to the default matrix (editors have no Members permissions).
        (await SetEditorMembersPermissionsAsync(allowed: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _operator.Dispose();
    }

    [Fact]
    public async Task EditorWithMembersPermissions_CannotGrantOwner()
    {
        var (workspace, _, editor, viewer) = await CreateWorkspaceAsync();
        var outsider = await factory.CreateUserAsync();
        using var client = factory.CreateClientFor(editor.User);

        using var addOwner = await client.PostAsJsonAsync(Members(workspace), new { email = outsider.Email, role = "Owner" }, Ct);
        using var promoteOther = await client.PutAsJsonAsync(Member(workspace, viewer.MembershipId), new { role = "Owner" }, Ct);
        using var promoteSelf = await client.PutAsJsonAsync(Member(workspace, editor.MembershipId), new { role = "Owner" }, Ct);

        await ShouldBeOwnerRoleRequiredAsync(addOwner);
        await ShouldBeOwnerRoleRequiredAsync(promoteOther);
        await ShouldBeOwnerRoleRequiredAsync(promoteSelf);
    }

    [Fact]
    public async Task EditorWithMembersPermissions_CannotDemoteOrRemoveOwner()
    {
        var (workspace, owner, editor, _) = await CreateWorkspaceAsync(secondOwner: true);
        using var client = factory.CreateClientFor(editor.User);

        using var demote = await client.PutAsJsonAsync(Member(workspace, owner.MembershipId), new { role = "Viewer" }, Ct);
        using var remove = await client.DeleteAsync(Member(workspace, owner.MembershipId), Ct);

        await ShouldBeOwnerRoleRequiredAsync(demote);
        await ShouldBeOwnerRoleRequiredAsync(remove);
    }

    [Fact]
    public async Task EditorWithMembersPermissions_StillManagesNonOwners()
    {
        var (workspace, _, editor, viewer) = await CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(editor.User);

        using var added = await client.PostAsJsonAsync(Members(workspace), new { email = (await factory.CreateUserAsync()).Email, role = "Viewer" }, Ct);
        using var changed = await client.PutAsJsonAsync(Member(workspace, viewer.MembershipId), new { role = "Editor" }, Ct);
        using var removed = await client.DeleteAsync(Member(workspace, viewer.MembershipId), Ct);

        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Owner_ManagesOwnerRole()
    {
        var (workspace, owner, _, viewer) = await CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(owner.User);

        using var added = await client.PostAsJsonAsync(Members(workspace), new { email = (await factory.CreateUserAsync()).Email, role = "Owner" }, Ct);
        using var promoted = await client.PutAsJsonAsync(Member(workspace, viewer.MembershipId), new { role = "Owner" }, Ct);
        using var demoted = await client.PutAsJsonAsync(Member(workspace, viewer.MembershipId), new { role = "Viewer" }, Ct);

        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        promoted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        demoted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Operator_ManagesOwnerRole_WithoutMembership()
    {
        var (workspace, owner, _, _) = await CreateWorkspaceAsync(secondOwner: true);

        using var added = await _operator.PostAsJsonAsync(Members(workspace), new { email = (await factory.CreateUserAsync()).Email, role = "Owner" }, Ct);
        using var removed = await _operator.DeleteAsync(Member(workspace, owner.MembershipId), Ct);

        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private sealed record Seat(User User, Guid MembershipId);

    private async Task<(Guid Workspace, Seat Owner, Seat Editor, Seat Viewer)> CreateWorkspaceAsync(bool secondOwner = false)
    {
        var owner = await factory.CreateUserAsync();
        var editor = await factory.CreateUserAsync();
        var viewer = await factory.CreateUserAsync();
        (User, WorkspaceRole)[] members = secondOwner
            ? [(owner, WorkspaceRole.Owner), (await factory.CreateUserAsync(), WorkspaceRole.Owner), (editor, WorkspaceRole.Editor), (viewer, WorkspaceRole.Viewer)]
            : [(owner, WorkspaceRole.Owner), (editor, WorkspaceRole.Editor), (viewer, WorkspaceRole.Viewer)];
        var workspace = await factory.CreateWorkspaceAsync(members: members);

        await using var scope = factory.Services.CreateAsyncScope();
        var ids = await scope.ServiceProvider.GetRequiredService<IAppDbContext>().WorkspaceMemberships
            .Where(m => m.WorkspaceId == workspace.Id)
            .ToDictionaryAsync(m => m.UserId, m => m.Id, Ct);

        return (workspace.Id, new Seat(owner, ids[owner.Id]), new Seat(editor, ids[editor.Id]), new Seat(viewer, ids[viewer.Id]));
    }

    private Task<HttpResponseMessage> SetEditorMembersPermissionsAsync(bool allowed)
        => _operator.PutAsJsonAsync(
            Matrix,
            new
            {
                changes = new[] { "Create", "Edit", "Delete" }
                    .Select(action => new { role = "Editor", area = "Members", action, isAllowed = allowed })
                    .Append(new { role = "Editor", area = "Members", action = "View", isAllowed = allowed })
            },
            Ct);

    private static async Task ShouldBeOwnerRoleRequiredAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct))!.Code.ShouldBe(WorkspacesErrors.OwnerRoleRequired);
    }

    private static Uri Members(Guid workspaceId) => new($"/api/workspaces/{workspaceId}/members", UriKind.Relative);

    private static Uri Member(Guid workspaceId, Guid membershipId)
        => new($"/api/workspaces/{workspaceId}/members/{membershipId}", UriKind.Relative);
}
