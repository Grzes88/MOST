using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Operator.Workspaces.Models;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Infrastructure.Exceptions;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Operator;

[Collection(ApiCollection.Name)]
public sealed class WorkspaceManagementTests(MostApiFactory factory)
{
    private static readonly Uri Workspaces = new("/api/operator/workspaces", UriKind.Relative);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_AddsWorkspaceWithOwnerMembership()
    {
        var owner = await factory.CreateUserAsync();
        using var client = await OperatorClientAsync();
        var slug = $"moja-kuchnia-{Guid.NewGuid():N}";

        using var response = await client.PostAsJsonAsync(Workspaces, new
        {
            name = "Moja Kuchnia",
            slug = slug.ToUpperInvariant(),
            industry = "Gastronomia",
            isDemo = false,
            ownerUserId = owner.Id
        }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await response.Content.ReadFromJsonAsync<Guid>(Ct);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var workspace = await db.Workspaces.SingleAsync(w => w.Id == id, Ct);
        workspace.Slug.ShouldBe(slug);
        workspace.DefaultLanguage.ShouldBe("pl");
        var membership = await db.WorkspaceMemberships.SingleAsync(m => m.WorkspaceId == id, Ct);
        membership.UserId.ShouldBe(owner.Id);
        membership.Role.ShouldBe(WorkspaceRole.Owner);
    }

    [Fact]
    public async Task Create_WithTakenSlug_IsConflict()
    {
        var existing = await factory.CreateWorkspaceAsync();
        var owner = await factory.CreateUserAsync();
        using var client = await OperatorClientAsync();

        using var response = await client.PostAsJsonAsync(Workspaces, new { name = "Kopia", slug = existing.Slug, ownerUserId = owner.Id }, Ct);

        (await ErrorAsync(response, HttpStatusCode.Conflict)).Code.ShouldBe(WorkspacesErrors.SlugTaken);
    }

    [Theory]
    [InlineData("operator")]
    [InlineData("Brak-Dostepu")]
    [InlineData("konto")]
    public async Task Create_WithReservedSlug_IsFieldError(string slug)
    {
        var owner = await factory.CreateUserAsync();
        using var client = await OperatorClientAsync();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var response = await client.PostAsJsonAsync(Workspaces, new { name = "Zarezerwowana", slug, ownerUserId = owner.Id }, Ct);

        var error = await ErrorAsync(response, HttpStatusCode.BadRequest);
        error.Errors.ShouldNotBeNull()["slug"].ShouldBe(["Tego adresu nie można użyć, bo jest zarezerwowany dla stron panelu. Wybierz inny."]);
    }

    [Fact]
    public async Task GetBySlug_FindsAnyWorkspace_ForTheOperatorOnly()
    {
        var workspace = await factory.CreateWorkspaceAsync();
        using var client = await OperatorClientAsync();

        var found = await client.GetFromJsonAsync<WorkspaceListItemDto>(
            new Uri($"{Workspaces}/by-slug/{workspace.Slug.ToUpperInvariant()}", UriKind.Relative), Ct);

        found.ShouldNotBeNull().Id.ShouldBe(workspace.Id);
        found.Slug.ShouldBe(workspace.Slug);

        using var unknown = await client.GetAsync(new Uri($"{Workspaces}/by-slug/nie-ma-{Guid.NewGuid():N}", UriKind.Relative), Ct);
        (await ErrorAsync(unknown, HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);

        using var member = factory.CreateClientFor(await factory.CreateUserAsync());
        using var denied = await member.GetAsync(new Uri($"{Workspaces}/by-slug/{workspace.Slug}", UriKind.Relative), Ct);
        (await ErrorAsync(denied, HttpStatusCode.Forbidden)).Code.ShouldBe(IdentityErrors.OperatorOnly);
    }

    [Fact]
    public async Task Create_WithUnknownOwner_IsNotFound()
    {
        using var client = await OperatorClientAsync();

        using var response = await client.PostAsJsonAsync(
            Workspaces,
            new { name = "Bez Właściciela", slug = $"ws-{Guid.NewGuid():N}", ownerUserId = Guid.CreateVersion7() },
            Ct);

        (await ErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
    }

    [Fact]
    public async Task Create_WithInvalidInput_ReturnsTranslatedFieldErrors()
    {
        using var client = await OperatorClientAsync();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("pl");

        using var response = await client.PostAsJsonAsync(Workspaces, new
        {
            name = "",
            slug = "Zła Nazwa",
            industry = new string('x', 81),
            defaultLanguage = "de",
            ownerUserId = Guid.Empty
        }, Ct);

        var error = await ErrorAsync(response, HttpStatusCode.BadRequest);
        error.Errors.ShouldNotBeNull();
        error.Errors.Keys.ShouldBe(["name", "slug", "industry", "defaultLanguage", "ownerUserId"], ignoreOrder: true);
        error.Errors["name"].ShouldBe(["Nazwa przestrzeni jest wymagana."]);
        error.Errors.Values.SelectMany(m => m).ShouldAllBe(message => !message.Contains('{'));
    }

    [Fact]
    public async Task NonOperator_CannotManageWorkspaces()
    {
        using var client = factory.CreateClientFor(await factory.CreateUserAsync());

        using var list = await client.GetAsync(Workspaces, Ct);

        (await ErrorAsync(list, HttpStatusCode.Forbidden)).Code.ShouldBe(IdentityErrors.OperatorOnly);
    }

    [Fact]
    public async Task List_SearchesByNameAndSlug_AndPages()
    {
        var marker = Guid.NewGuid().ToString("N")[..8];
        var owner = await factory.CreateUserAsync();
        using var client = await OperatorClientAsync();
        foreach (var (name, slug) in new[]
                 {
                     ($"Piekarnia {marker} Alfa", $"alfa-{marker}"),
                     ($"Piekarnia {marker} Beta", $"beta-{marker}"),
                     ("Kwiaciarnia", $"kwiaty-{marker}")
                 })
        {
            using var created = await client.PostAsJsonAsync(Workspaces, new { name, slug, ownerUserId = owner.Id }, Ct);
            created.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var byName = await GetAsync(client, $"?search=PIEKARNIA {marker}");
        var bySlug = await GetAsync(client, $"?search=kwiaty-{marker}");
        var paged = await GetAsync(client, $"?search={marker}&page=2&pageSize=2");

        byName.Items.Select(w => w.Slug).ShouldBe([$"alfa-{marker}", $"beta-{marker}"]);
        bySlug.Items.ShouldHaveSingleItem().Name.ShouldBe("Kwiaciarnia");
        paged.TotalCount.ShouldBe(3);
        paged.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SuspendAndResume_ApplyToMembersAtOnce()
    {
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (member, WorkspaceRole.Owner));
        using var memberClient = factory.CreateClientFor(member);
        using var operatorClient = await OperatorClientAsync();
        var scopeUri = new Uri($"/api/workspaces/{workspace.Id}/test-scope", UriKind.Relative);
        (await memberClient.GetAsync(scopeUri, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await operatorClient.PostAsync(new Uri($"{Workspaces}/{workspace.Id}/suspend", UriKind.Relative), null, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var suspended = await memberClient.GetAsync(scopeUri, Ct))
        {
            (await ErrorAsync(suspended, HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceSuspended);
        }

        (await operatorClient.GetAsync(scopeUri, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await operatorClient.PostAsync(new Uri($"{Workspaces}/{workspace.Id}/resume", UriKind.Relative), null, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await memberClient.GetAsync(scopeUri, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Suspend_UnknownWorkspace_IsNotFound()
    {
        using var client = await OperatorClientAsync();

        using var response = await client.PostAsync(new Uri($"{Workspaces}/{Guid.CreateVersion7()}/suspend", UriKind.Relative), null, Ct);

        (await ErrorAsync(response, HttpStatusCode.NotFound)).Code.ShouldBe(CommonErrors.NotFound);
    }

    private async Task<HttpClient> OperatorClientAsync()
        => factory.CreateClientFor(await factory.CreateUserAsync(isOperator: true));

    private static async Task<PagedResult<WorkspaceListItemDto>> GetAsync(HttpClient client, string query)
        => (await client.GetFromJsonAsync<PagedResult<WorkspaceListItemDto>>(new Uri($"{Workspaces}{query}", UriKind.Relative), Ct))!;

    private static async Task<ErrorResponse> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return (await response.Content.ReadFromJsonAsync<ErrorResponse>(Ct)).ShouldNotBeNull();
    }
}
