using System.Net.Http.Json;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Enums;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Identity;

[Collection(ApiCollection.Name)]
public sealed class MeWorkspacesTests(MostApiFactory factory)
{
    private static readonly Uri Me = new("/api/account/me", UriKind.Relative);

    [Fact]
    public async Task Owner_SeesOnlyOwnWorkspaces_WithRoles()
    {
        var ct = TestContext.Current.CancellationToken;
        var anna = await factory.CreateUserAsync();
        var piotr = await factory.CreateUserAsync();
        var annasOwn = await factory.CreateWorkspaceAsync(members: (anna, WorkspaceRole.Owner));
        var shared = await factory.CreateWorkspaceAsync(suspended: true, members: [(anna, WorkspaceRole.Viewer), (piotr, WorkspaceRole.Owner)]);
        var piotrsOwn = await factory.CreateWorkspaceAsync(members: (piotr, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(anna);

        var me = await client.GetFromJsonAsync<MeDto>(Me, TestJson.Options, ct);

        me!.Workspaces.ShouldBe(
            [
                new MeWorkspaceDto(annasOwn.Id, annasOwn.Name, annasOwn.Slug, WorkspaceRole.Owner, IsSuspended: false),
                new MeWorkspaceDto(shared.Id, shared.Name, shared.Slug, WorkspaceRole.Viewer, IsSuspended: true)
            ],
            ignoreOrder: true);
        me.Workspaces.ShouldNotContain(w => w.Id == piotrsOwn.Id);
    }

    [Fact]
    public async Task Role_IsWrittenAsText()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = await factory.CreateUserAsync();
        await factory.CreateWorkspaceAsync(members: (user, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(user);

        using var json = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(Me, ct));

        var role = json.RootElement.GetProperty("workspaces")[0].GetProperty("role");
        role.ValueKind.ShouldBe(System.Text.Json.JsonValueKind.String);
        role.GetString().ShouldBe("Owner");
    }
}
