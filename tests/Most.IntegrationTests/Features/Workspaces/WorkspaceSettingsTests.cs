using System.Net;
using System.Net.Http.Json;
using Most.Application.Features.Workspaces.Workspaces.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.TestEndpoints;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Workspaces;

[Collection(ApiCollection.Name)]
public sealed class WorkspaceSettingsTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Owner_ReadsAndUpdatesSettings_AndCacheShowsNewNameAtOnce()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        // Warm the execution-context cache with the old name.
        (await client.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct))!
            .Name.ShouldBe(workspace.Name);

        using var updated = await client.PutAsJsonAsync(
            WorkspaceUri(workspace.Id),
            new { name = "Kuchnia Mamy", industry = "Gastronomia", defaultLanguage = "en" },
            Ct);
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var dto = await client.GetFromJsonAsync<WorkspaceDto>(WorkspaceUri(workspace.Id), TestJson.Options, Ct);
        dto!.Name.ShouldBe("Kuchnia Mamy");
        dto.Industry.ShouldBe("Gastronomia");
        dto.DefaultLanguage.ShouldBe("en");
        (await client.GetFromJsonAsync<WorkspaceScopeController.ScopeDto>(ScopeUri(workspace.Id), TestJson.Options, Ct))!
            .Name.ShouldBe("Kuchnia Mamy");
    }

    [Theory]
    [InlineData(WorkspaceRole.Editor)]
    [InlineData(WorkspaceRole.Viewer)]
    public async Task NonOwner_CannotReadOrEditSettings(WorkspaceRole role)
    {
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (member, role));
        using var client = factory.CreateClientFor(member);

        using var read = await client.GetAsync(WorkspaceUri(workspace.Id), Ct);
        using var edit = await client.PutAsJsonAsync(WorkspaceUri(workspace.Id), new { name = "Nowa", defaultLanguage = "pl" }, Ct);

        (await ErrorAsync(read, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.PermissionDenied);
        (await ErrorAsync(edit, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.PermissionDenied);
    }

    [Fact]
    public async Task Update_WithInvalidInput_ReturnsFieldErrors()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        using var response = await client.PutAsJsonAsync(WorkspaceUri(workspace.Id), new { name = "ab", defaultLanguage = "de" }, Ct);

        var error = await ErrorAsync(response, HttpStatusCode.BadRequest);
        error.Errors!.Keys.ShouldBe(["name", "defaultLanguage"], ignoreOrder: true);
    }

    private static Uri WorkspaceUri(Guid id) => new($"/api/workspaces/{id}", UriKind.Relative);

    private static Uri ScopeUri(Guid id) => new($"/api/workspaces/{id}/test-scope", UriKind.Relative);

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
