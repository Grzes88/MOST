using System.Net;
using Most.Core.Enums;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Localization;

/// <summary>Order: user profile → Accept-Language → workspace default language → pl.</summary>
[Collection(ApiCollection.Name)]
public sealed class WorkspaceLanguageTests(MostApiFactory factory)
{
    [Theory]
    [InlineData(null, "en")]
    [InlineData("pl", "pl")]
    public async Task WorkspaceLanguage_AppliesOnlyWithoutAcceptLanguage(string? acceptLanguage, string expected)
    {
        var user = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(defaultLanguage: "en", members: (user, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(user);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/api/workspaces/{workspace.Id}/test-scope/missing", UriKind.Relative));
        if (acceptLanguage is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(acceptLanguage);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentLanguage.ShouldBe([expected]);
    }

    [Fact]
    public async Task OutsideWorkspace_DefaultLanguageApplies()
    {
        using var client = factory.CreateClientFor(await factory.CreateUserAsync());

        using var response = await client.GetAsync(new Uri($"/api/test/items/{Guid.CreateVersion7()}", UriKind.Relative), TestContext.Current.CancellationToken);

        response.Content.Headers.ContentLanguage.ShouldBe(["pl"]);
    }
}
