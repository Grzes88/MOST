using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Workspaces.Members.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.TestEndpoints;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Workspaces;

[Collection(ApiCollection.Name)]
public sealed class MembersTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Owner_AddsListsChangesAndRemovesMember()
    {
        var owner = await factory.CreateUserAsync();
        var newcomer = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        using var added = await client.PostAsJsonAsync(MembersUri(workspace.Id), new { email = newcomer.Email, role = "Viewer" }, Ct);
        added.StatusCode.ShouldBe(HttpStatusCode.Created);
        var membershipId = await added.Content.ReadFromJsonAsync<Guid>(Ct);

        var members = await client.GetFromJsonAsync<PagedResult<MemberDto>>(MembersUri(workspace.Id), TestJson.Options, Ct);
        members!.Items.Select(m => (m.UserId, m.Role)).ShouldBe([(owner.Id, WorkspaceRole.Owner), (newcomer.Id, WorkspaceRole.Viewer)], ignoreOrder: true);

        using var changed = await client.PutAsJsonAsync(
            MemberUri(workspace.Id, membershipId),
            new { role = "Editor", requiresPublishApproval = true },
            Ct);
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var editor = (await client.GetFromJsonAsync<PagedResult<MemberDto>>(MembersUri(workspace.Id), TestJson.Options, Ct))!
            .Items.Single(m => m.Id == membershipId);
        editor.Role.ShouldBe(WorkspaceRole.Editor);
        editor.RequiresPublishApproval.ShouldBeTrue();

        using var removed = await client.DeleteAsync(MemberUri(workspace.Id, membershipId), Ct);
        removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<PagedResult<MemberDto>>(MembersUri(workspace.Id), TestJson.Options, Ct))!
            .Items.ShouldNotContain(m => m.Id == membershipId);
    }

    [Fact]
    public async Task Editor_GetsPermissionDenied_OnDeleteMember()
    {
        var owner = await factory.CreateUserAsync();
        var editor = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: [(owner, WorkspaceRole.Owner), (editor, WorkspaceRole.Editor)]);
        var ownerMembership = await MembershipIdAsync(workspace.Id, owner.Id);
        using var client = factory.CreateClientFor(editor);

        using var response = await client.DeleteAsync(MemberUri(workspace.Id, ownerMembership), Ct);

        (await ErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.PermissionDenied);
    }

    [Fact]
    public async Task LastOwner_CannotBeDemotedOrRemoved()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        var ownerMembership = await MembershipIdAsync(workspace.Id, owner.Id);
        using var client = factory.CreateClientFor(owner);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var demoted = await client.PutAsJsonAsync(MemberUri(workspace.Id, ownerMembership), new { role = "Editor" }, Ct);
        using var removed = await client.DeleteAsync(MemberUri(workspace.Id, ownerMembership), Ct);

        var demoteError = await ErrorAsync(demoted, HttpStatusCode.BadRequest);
        demoteError.Code.ShouldBe(WorkspacesErrors.LastOwner);
        demoteError.Reason.ShouldStartWith("Przestrzeń musi mieć co najmniej jednego właściciela.");
        (await ErrorAsync(removed, HttpStatusCode.BadRequest)).Code.ShouldBe(WorkspacesErrors.LastOwner);
    }

    [Fact]
    public async Task OneOfTwoOwners_CanBeDemoted_ThenTheOtherIsLast()
    {
        var first = await factory.CreateUserAsync();
        var second = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: [(first, WorkspaceRole.Owner), (second, WorkspaceRole.Owner)]);
        var secondMembership = await MembershipIdAsync(workspace.Id, second.Id);
        var firstMembership = await MembershipIdAsync(workspace.Id, first.Id);
        using var client = factory.CreateClientFor(first);

        using var demoted = await client.PutAsJsonAsync(MemberUri(workspace.Id, secondMembership), new { role = "Viewer" }, Ct);
        demoted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var lastOwner = await client.DeleteAsync(MemberUri(workspace.Id, firstMembership), Ct);
        (await ErrorAsync(lastOwner, HttpStatusCode.BadRequest)).Code.ShouldBe(WorkspacesErrors.LastOwner);
    }

    [Fact]
    public async Task ChangedRole_AppliesToNextRequest()
    {
        var owner = await factory.CreateUserAsync();
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: [(owner, WorkspaceRole.Owner), (member, WorkspaceRole.Viewer)]);
        var membership = await MembershipIdAsync(workspace.Id, member.Id);
        using var ownerClient = factory.CreateClientFor(owner);
        using var memberClient = factory.CreateClientFor(member);
        var scope = new Uri($"/api/workspaces/{workspace.Id}/test-scope", UriKind.Relative);
        (await memberClient.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(scope, TestJson.Options, Ct))!.Role.ShouldBe(WorkspaceRole.Viewer);

        (await ownerClient.PutAsJsonAsync(MemberUri(workspace.Id, membership), new { role = "Owner" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await memberClient.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(scope, TestJson.Options, Ct))!.Role.ShouldBe(WorkspaceRole.Owner);
    }

    [Fact]
    public async Task RemovedMember_LosesAccessAtOnce()
    {
        var owner = await factory.CreateUserAsync();
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: [(owner, WorkspaceRole.Owner), (member, WorkspaceRole.Editor)]);
        var membership = await MembershipIdAsync(workspace.Id, member.Id);
        using var ownerClient = factory.CreateClientFor(owner);
        using var memberClient = factory.CreateClientFor(member);
        var scope = new Uri($"/api/workspaces/{workspace.Id}/test-scope", UriKind.Relative);
        (await memberClient.GetAsync(scope, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ownerClient.DeleteAsync(MemberUri(workspace.Id, membership), Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var response = await memberClient.GetAsync(scope, Ct);
        (await ErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
    }

    [Fact]
    public async Task MembershipOfAnotherWorkspace_IsNotFound()
    {
        var owner = await factory.CreateUserAsync();
        var stranger = await factory.CreateUserAsync();
        var mine = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        var other = await factory.CreateWorkspaceAsync(members: [(stranger, WorkspaceRole.Owner), (await factory.CreateUserAsync(), WorkspaceRole.Owner)]);
        var foreignMembership = await MembershipIdAsync(other.Id, stranger.Id);
        using var client = factory.CreateClientFor(owner);

        using var changed = await client.PutAsJsonAsync(MemberUri(mine.Id, foreignMembership), new { role = "Viewer" }, Ct);
        using var removed = await client.DeleteAsync(MemberUri(mine.Id, foreignMembership), Ct);

        (await ErrorAsync(changed, HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
        (await ErrorAsync(removed, HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
        (await MembershipIdAsync(other.Id, stranger.Id)).ShouldBe(foreignMembership);
    }

    [Fact]
    public async Task Add_ExistingMember_IsConflict_AndUnknownUserIsNotFound()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var duplicate = await client.PostAsJsonAsync(MembersUri(workspace.Id), new { email = owner.Email.ToUpperInvariant(), role = "Editor" }, Ct);
        using var unknown = await client.PostAsJsonAsync(MembersUri(workspace.Id), new { email = "nobody-here@example.com", role = "Editor" }, Ct);

        (await ErrorAsync(duplicate, HttpStatusCode.Conflict)).Code.ShouldBe(WorkspacesErrors.AlreadyMember);
        var notFound = await ErrorAsync(unknown, HttpStatusCode.NotFound);
        notFound.Code.ShouldBe(WorkspacesErrors.AccountNotFound);
        notFound.Reason.ShouldBe("Nie ma konta z adresem nobody-here@example.com. Poproś operatora o jego założenie.");
    }

    [Fact]
    public async Task Viewer_CannotSeeMembers()
    {
        var viewer = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: [(await factory.CreateUserAsync(), WorkspaceRole.Owner), (viewer, WorkspaceRole.Viewer)]);
        using var client = factory.CreateClientFor(viewer);

        using var response = await client.GetAsync(MembersUri(workspace.Id), Ct);

        (await ErrorAsync(response, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.PermissionDenied);
    }

    private async Task<Guid> MembershipIdAsync(Guid workspaceId, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAppDbContext>().WorkspaceMemberships
            .Where(m => m.WorkspaceId == workspaceId && m.UserId == userId)
            .Select(m => m.Id)
            .SingleAsync(Ct);
    }

    private static Uri MembersUri(Guid workspaceId) => new($"/api/workspaces/{workspaceId}/members", UriKind.Relative);

    private static Uri MemberUri(Guid workspaceId, Guid membershipId)
        => new($"/api/workspaces/{workspaceId}/members/{membershipId}", UriKind.Relative);

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
