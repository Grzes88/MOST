using System.Net;
using System.Net.Http.Json;
using Most.Application.Common;
using Most.Application.Features.Operator.Workspaces.Models;
using Most.Application.Features.Workspaces.Site.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Features.Content;
using Most.IntegrationTests.Features.Workspaces;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Operator;

/// <summary>The blog domain is set by the operator only and belongs to one workspace (spec 006b).</summary>
[Collection(ApiCollection.Name)]
public sealed class SiteDomainTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Operator_SetsDomain_NormalizedAndVisibleToTheClientAndInTheList_WithARebuild()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);
        using var op = await OperatorClientAsync();
        var domain = UniqueDomain();

        using var response = await op.PutAsJsonAsync(DomainUri(workspace.Id), new { domain = $" {domain.ToUpperInvariant()}. " }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync(Ct));
        var site = (await client.GetFromJsonAsync<WorkspaceSiteDto>(SiteSettingsTests.SiteUri(workspace.Id), TestJson.Options, Ct))!;
        site.Domain.ShouldBe(domain);
        site.DisplayName.ShouldBe(workspace.Name);
        factory.Rebuilds.CountFor(workspace.Id).ShouldBe(1);

        var list = await op.GetFromJsonAsync<PagedResult<WorkspaceListItemDto>>(
            new Uri($"/api/operator/workspaces?search={workspace.Slug}", UriKind.Relative), TestJson.Options, Ct);
        list!.Items.ShouldHaveSingleItem().SiteDomain.ShouldBe(domain);

        // The client's own save keeps the domain.
        using var saved = await client.PutAsJsonAsync(SiteSettingsTests.SiteUri(workspace.Id), SiteSettingsTests.ValidBody(), Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<WorkspaceSiteDto>(SiteSettingsTests.SiteUri(workspace.Id), TestJson.Options, Ct))!
            .Domain.ShouldBe(domain);

        // Empty removes it.
        using var removed = await op.PutAsJsonAsync(DomainUri(workspace.Id), new { domain = (string?)null }, Ct);
        removed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<WorkspaceSiteDto>(SiteSettingsTests.SiteUri(workspace.Id), TestJson.Options, Ct))!
            .Domain.ShouldBeNull();
    }

    [Fact]
    public async Task SecondWorkspaceWithTheSameDomain_GetsConflict()
    {
        var first = await factory.CreateWorkspaceAsync();
        var second = await factory.CreateWorkspaceAsync();
        using var op = await OperatorClientAsync();
        var domain = UniqueDomain();

        using (var taken = await op.PutAsJsonAsync(DomainUri(first.Id), new { domain }, Ct))
        {
            taken.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var conflict = await op.PutAsJsonAsync(DomainUri(second.Id), new { domain = domain.ToUpperInvariant() }, Ct);

        (await conflict.ErrorAsync(HttpStatusCode.Conflict)).Code.ShouldBe(WorkspacesErrors.SiteDomainTaken);

        // Setting it again on the same workspace is fine.
        using var same = await op.PutAsJsonAsync(DomainUri(first.Id), new { domain }, Ct);
        same.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData("https://rondelek.goodpages.eu")]
    [InlineData("rondelek.goodpages.eu/blog")]
    [InlineData("localhost")]
    [InlineData("rondelek goodpages.eu")]
    public async Task InvalidDomain_IsRejected(string domain)
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var op = await OperatorClientAsync();

        using var response = await op.PutAsJsonAsync(DomainUri(workspace.Id), new { domain }, Ct);

        (await response.ErrorAsync(HttpStatusCode.BadRequest)).Errors!.Keys.ShouldBe(["domain"]);
    }

    [Fact]
    public async Task UnknownWorkspace_IsNotFound()
    {
        using var op = await OperatorClientAsync();

        using var response = await op.PutAsJsonAsync(DomainUri(Guid.NewGuid()), new { domain = UniqueDomain() }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Owner_IsNotAllowedToSetTheDomain()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        using var response = await client.PutAsJsonAsync(DomainUri(workspace.Id), new { domain = UniqueDomain() }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetFromJsonAsync<WorkspaceSiteDto>(SiteSettingsTests.SiteUri(workspace.Id), TestJson.Options, Ct))!
            .Domain.ShouldBeNull();
        factory.Rebuilds.CountFor(workspace.Id).ShouldBe(0);
    }

    internal static Uri DomainUri(Guid workspaceId) => new($"/api/operator/workspaces/{workspaceId}/site/domain", UriKind.Relative);

    internal static string UniqueDomain() => $"blog-{Guid.NewGuid():N}.goodpages.test";

    private async Task<HttpClient> OperatorClientAsync()
        => factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));
}
