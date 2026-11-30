using System.Net;
using System.Net.Http.Json;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;

namespace Most.IntegrationTests.Workspaces;

[Collection(ApiCollection.Name)]
public sealed class PermissionTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(WorkspaceRole.Owner, HttpStatusCode.OK)]
    [InlineData(WorkspaceRole.Editor, HttpStatusCode.Forbidden)]
    [InlineData(WorkspaceRole.Viewer, HttpStatusCode.Forbidden)]
    public async Task MembersDelete_FollowsRole(WorkspaceRole role, HttpStatusCode expected)
    {
        var user = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (user, role));
        using var client = factory.CreateClientFor(user);

        using var response = await client.DeleteAsync(Uri(workspace.Id, "members"), Ct);

        response.StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task Denied_ReturnsTranslatedPermissionDenied()
    {
        var editor = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (editor, WorkspaceRole.Editor));
        using var client = factory.CreateClientFor(editor);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var response = await client.DeleteAsync(Uri(workspace.Id, "members"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct);
        error!.Code.ShouldBe(WorkspacesErrors.PermissionDenied);
        error.Reason.ShouldBe("Twoja rola w tej przestrzeni nie pozwala na tę operację.");
    }

    [Fact]
    public async Task Viewer_CanView()
    {
        var viewer = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (viewer, WorkspaceRole.Viewer));
        using var client = factory.CreateClientFor(viewer);

        using var response = await client.GetAsync(Uri(workspace.Id, "content"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Operator_MayDoEverything_WithoutMembership()
    {
        var workspace = await factory.CreateWorkspaceAsync(suspended: true);
        using var client = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        using var response = await client.DeleteAsync(Uri(workspace.Id, "members"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task NonMember_GetsAccessDenied_BeforePermissionCheck()
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClientFor(await factory.CreateUserAsync());

        using var response = await client.DeleteAsync(Uri(workspace.Id, "members"), Ct);

        (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct))!.Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
    }

    [Fact]
    public async Task Anonymous_IsUnauthorized()
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync(Uri(workspace.Id, "members"), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static Uri Uri(Guid workspaceId, string path)
        => new($"/api/workspaces/{workspaceId}/test-permission/{path}", UriKind.Relative);
}
