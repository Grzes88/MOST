using System.Net;
using System.Net.Http.Json;
using Most.Application.Features.Operator.Permissions.Models;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Operator;

[Collection(ApiCollection.Name)]
public sealed class RolePermissionManagementTests(MostApiFactory factory)
{
    private static readonly Uri Matrix = new("/api/operator/role-permissions", UriKind.Relative);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Operator_ReadsWholeMatrix()
    {
        using var client = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        var matrix = await client.GetFromJsonAsync<List<RolePermissionDto>>(Matrix, TestJson.Options, Ct);

        matrix!.Count.ShouldBe(DefaultRolePermissions.All.Count);
        matrix.ShouldContain(new RolePermissionDto(WorkspaceRole.Owner, Area.Members, PermissionAction.Delete, true));
    }

    [Fact]
    public async Task MatrixChange_AppliesWithoutRestart()
    {
        // Viewer × Site × Publish is used only by this test (see PermissionProbeController).
        var viewer = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: [(await factory.CreateUserAsync(), WorkspaceRole.Owner), (viewer, WorkspaceRole.Viewer)]);
        using var viewerClient = factory.CreateClientFor(viewer);
        using var operatorClient = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));
        var publish = new Uri($"/api/workspaces/{workspace.Id}/test-permission/site/publish", UriKind.Relative);

        // Loads the viewer's permissions into the cache.
        (await viewerClient.PostAsync(publish, null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        try
        {
            (await SetViewerSitePublishAsync(operatorClient, allowed: true)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await viewerClient.PostAsync(publish, null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        finally
        {
            (await SetViewerSitePublishAsync(operatorClient, allowed: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await viewerClient.PostAsync(publish, null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task NonOperator_CannotReadOrChangeMatrix()
    {
        using var client = factory.CreateClientFor(await factory.CreateUserAsync());

        using var read = await client.GetAsync(Matrix, Ct);
        using var change = await client.PutAsJsonAsync(Matrix, new { changes = new[] { new { role = "Viewer", area = "Site", action = "Publish", isAllowed = true } } }, Ct);

        (await ErrorAsync(read, HttpStatusCode.Forbidden)).Code.ShouldBe(IdentityErrors.OperatorOnly);
        (await ErrorAsync(change, HttpStatusCode.Forbidden)).Code.ShouldBe(IdentityErrors.OperatorOnly);
    }

    [Fact]
    public async Task EmptyOrUnknownChanges_AreRejected()
    {
        using var client = factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

        using var empty = await client.PutAsJsonAsync(Matrix, new { changes = Array.Empty<object>() }, Ct);
        using var unknown = await client.PutAsJsonAsync(Matrix, new { changes = new[] { new { role = 99, area = 1, action = 1, isAllowed = true } } }, Ct);

        (await ErrorAsync(empty, HttpStatusCode.BadRequest)).Errors!.Keys.ShouldContain("changes");
        (await ErrorAsync(unknown, HttpStatusCode.BadRequest)).Code.ShouldBe(CommonErrors.ValidationFailed);
    }

    private static Task<HttpResponseMessage> SetViewerSitePublishAsync(HttpClient client, bool allowed)
        => client.PutAsJsonAsync(
            Matrix,
            new { changes = new[] { new { role = "Viewer", area = "Site", action = "Publish", isAllowed = allowed } } },
            Ct);

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
