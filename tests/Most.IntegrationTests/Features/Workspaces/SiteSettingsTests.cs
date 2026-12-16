using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;
using Most.Application.Features.Workspaces.Site.Models;
using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.IntegrationTests.Auth;
using Most.IntegrationTests.Features.Content;
using Most.IntegrationTests.Workspaces;

namespace Most.IntegrationTests.Features.Workspaces;

/// <summary>Blog settings in the Admin API (spec 006b): defaults, validation, permissions and isolation.</summary>
[Collection(ApiCollection.Name)]
public sealed class SiteSettingsTests(MostApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WorkspaceWithoutSettings_GetsDefaults()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        var site = await GetAsync(client, workspace.Id);

        site.ShouldBe(new WorkspaceSiteDto(
            workspace.Name, null, WorkspaceSite.DefaultAccentColor, null, SiteSocialLinks.None, null, null, null));
    }

    [Fact]
    public async Task Owner_SavesSettings_AndReadsThemBack_NormalizedAndRebuildRequested()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        using var saved = await client.PutAsJsonAsync(SiteUri(workspace.Id), ValidBody() with { AccentColor = "#1f5c43 " }, Ct);
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent, await saved.Content.ReadAsStringAsync(Ct));

        var site = await GetAsync(client, workspace.Id);
        site.DisplayName.ShouldBe("Rondelek");
        site.Tagline.ShouldBe("Przepisy na co dzień");
        site.AccentColor.ShouldBe("#1F5C43");
        site.ContactEmail.ShouldBe("kontakt@rondelek.test");
        site.SocialLinks.ShouldBe(new SiteSocialLinks(
            YouTube: "https://www.youtube.com/@rondelek",
            Instagram: "https://instagram.com/rondelek",
            Pinterest: "https://pl.pinterest.com/rondelek"));
        site.About.ShouldBe("# O mnie\n\nGotuję **codziennie**.");
        site.PrivacyPolicy.ShouldBe("Nie zbieramy ciasteczek.");
        site.Domain.ShouldBeNull();
        factory.Rebuilds.CountFor(workspace.Id).ShouldBe(1);

        // A second save updates the same row.
        using var again = await client.PutAsJsonAsync(SiteUri(workspace.Id), ValidBody() with { Tagline = null }, Ct);
        again.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(client, workspace.Id)).Tagline.ShouldBeNull();
        factory.Rebuilds.CountFor(workspace.Id).ShouldBe(2);
    }

    [Fact]
    public async Task DomainInTheBody_IsIgnored_TheClientCannotChangeIt()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        using var saved = await client.PutAsJsonAsync(
            SiteUri(workspace.Id),
            new { displayName = "Rondelek", accentColor = "#C2410C", domain = $"{Guid.NewGuid():N}.example.test" },
            Ct);

        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(client, workspace.Id)).Domain.ShouldBeNull();
    }

    [Theory]
    [InlineData("accentColor", "C2410C", WorkspacesErrors.SiteAccentColorInvalid)]
    [InlineData("accentColor", "#FFD700", WorkspacesErrors.SiteAccentContrastTooLow)]
    [InlineData("displayName", "", WorkspacesErrors.SiteNameRequired)]
    [InlineData("contactEmail", "nie-email", WorkspacesErrors.SiteContactEmailInvalid)]
    [InlineData("socialLinks.Instagram", "http://instagram.com/rondelek", WorkspacesErrors.SiteSocialLinkInvalid)]
    [InlineData("socialLinks.Instagram", "https://instagram.com.evil.test/rondelek", WorkspacesErrors.SiteSocialLinkInvalid)]
    [InlineData("socialLinks.YouTube", "https://evil.test/?u=youtube.com", WorkspacesErrors.SiteSocialLinkInvalid)]
    [InlineData("socialLinks.Facebook", "javascript:alert(1)", WorkspacesErrors.SiteSocialLinkInvalid)]
    public async Task InvalidInput_IsRejected_WithAFieldError(string field, string value, string code)
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);
        var body = field switch
        {
            "accentColor" => ValidBody() with { AccentColor = value },
            "displayName" => ValidBody() with { DisplayName = value },
            "contactEmail" => ValidBody() with { ContactEmail = value },
            "socialLinks.Instagram" => ValidBody() with { SocialLinks = new SiteSocialLinks(Instagram: value) },
            "socialLinks.YouTube" => ValidBody() with { SocialLinks = new SiteSocialLinks(YouTube: value) },
            _ => ValidBody() with { SocialLinks = new SiteSocialLinks(Facebook: value) }
        };

        using var response = await client.PutAsJsonAsync(SiteUri(workspace.Id), body, Ct);

        var error = await response.ErrorAsync(HttpStatusCode.BadRequest);
        error.Errors!.Keys.ShouldBe([field]);
        error.Errors[field].ShouldContain(Localized(code));
        factory.Rebuilds.CountFor(workspace.Id).ShouldBe(0);
    }

    [Fact]
    public async Task TextsOverTheirLimits_AreRejected()
    {
        var owner = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (owner, WorkspaceRole.Owner));
        using var client = factory.CreateClientFor(owner);

        using var response = await client.PutAsJsonAsync(
            SiteUri(workspace.Id),
            ValidBody() with
            {
                DisplayName = new string('a', WorkspaceSite.DisplayNameMaxLength + 1),
                Tagline = new string('a', WorkspaceSite.TaglineMaxLength + 1),
                About = new string('a', WorkspaceSite.AboutMaxLength + 1),
                PrivacyPolicy = new string('a', WorkspaceSite.PrivacyPolicyMaxLength + 1)
            },
            Ct);

        var error = await response.ErrorAsync(HttpStatusCode.BadRequest);
        error.Errors!.Keys.ShouldBe(["displayName", "tagline", "about", "privacyPolicy"], ignoreOrder: true);

        // Exactly at the limits is fine.
        using var atLimits = await client.PutAsJsonAsync(
            SiteUri(workspace.Id),
            ValidBody() with
            {
                DisplayName = new string('a', WorkspaceSite.DisplayNameMaxLength),
                Tagline = new string('a', WorkspaceSite.TaglineMaxLength),
                About = new string('a', WorkspaceSite.AboutMaxLength),
                PrivacyPolicy = new string('a', WorkspaceSite.PrivacyPolicyMaxLength)
            },
            Ct);
        atLimits.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    /// <summary>The default matrix (spec 002): owner and editor edit the site, a viewer cannot see it.</summary>
    [Theory]
    [InlineData(WorkspaceRole.Owner, HttpStatusCode.OK, HttpStatusCode.NoContent)]
    [InlineData(WorkspaceRole.Editor, HttpStatusCode.OK, HttpStatusCode.NoContent)]
    [InlineData(WorkspaceRole.Viewer, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden)]
    public async Task Permissions_FollowTheRoleMatrix(WorkspaceRole role, HttpStatusCode read, HttpStatusCode edit)
    {
        var member = await factory.CreateUserAsync();
        var workspace = await factory.CreateWorkspaceAsync(members: (member, role));
        using var client = factory.CreateClientFor(member);

        using var readResponse = await client.GetAsync(SiteUri(workspace.Id), Ct);
        using var editResponse = await client.PutAsJsonAsync(SiteUri(workspace.Id), ValidBody(), Ct);

        readResponse.StatusCode.ShouldBe(read);
        editResponse.StatusCode.ShouldBe(edit);
    }

    [Fact]
    public async Task UserOfWorkspaceA_CannotReadOrChangeSettingsOfWorkspaceB()
    {
        var ownerA = await factory.CreateUserAsync();
        var ownerB = await factory.CreateUserAsync();
        var workspaceA = await factory.CreateWorkspaceAsync(members: (ownerA, WorkspaceRole.Owner));
        var workspaceB = await factory.CreateWorkspaceAsync(members: (ownerB, WorkspaceRole.Owner));
        using var clientA = factory.CreateClientFor(ownerA);
        using var clientB = factory.CreateClientFor(ownerB);
        using (var savedB = await clientB.PutAsJsonAsync(SiteUri(workspaceB.Id), ValidBody() with { DisplayName = "Blog B" }, Ct))
        {
            savedB.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var read = await clientA.GetAsync(SiteUri(workspaceB.Id), Ct);
        using var edit = await clientA.PutAsJsonAsync(SiteUri(workspaceB.Id), ValidBody() with { DisplayName = "Przejęty" }, Ct);

        (await read.ErrorAsync(HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
        (await edit.ErrorAsync(HttpStatusCode.Forbidden)).Code.ShouldBe(WorkspacesErrors.WorkspaceAccessDenied);
        (await GetAsync(clientB, workspaceB.Id)).DisplayName.ShouldBe("Blog B");

        // A's own settings stay A's: saving them does not touch B's row.
        using var savedA = await clientA.PutAsJsonAsync(SiteUri(workspaceA.Id), ValidBody() with { DisplayName = "Blog A" }, Ct);
        savedA.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await GetAsync(clientA, workspaceA.Id)).DisplayName.ShouldBe("Blog A");
        (await GetAsync(clientB, workspaceB.Id)).DisplayName.ShouldBe("Blog B");
    }

    /// <summary>The Polish text of a code, as the API sends it to a request without Accept-Language.</summary>
    private string Localized(string code)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pl");
        try
        {
            using var scope = factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<IMessageLocalizer>().Localize(code);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    internal static Uri SiteUri(Guid workspaceId) => new($"/api/workspaces/{workspaceId}/site", UriKind.Relative);

    internal static SiteBody ValidBody() => new(
        DisplayName: "Rondelek",
        Tagline: "Przepisy na co dzień",
        AccentColor: "#C2410C",
        ContactEmail: "kontakt@rondelek.test",
        SocialLinks: new SiteSocialLinks(
            YouTube: "https://www.youtube.com/@rondelek",
            Instagram: "https://instagram.com/rondelek",
            Pinterest: "https://pl.pinterest.com/rondelek"),
        About: "# O mnie\n\nGotuję **codziennie**.",
        PrivacyPolicy: "Nie zbieramy ciasteczek.");

    private static async Task<WorkspaceSiteDto> GetAsync(HttpClient client, Guid workspaceId)
        => (await client.GetFromJsonAsync<WorkspaceSiteDto>(SiteUri(workspaceId), TestJson.Options, Ct)).ShouldNotBeNull();

    internal sealed record SiteBody(
        string DisplayName,
        string? Tagline,
        string AccentColor,
        string? ContactEmail,
        SiteSocialLinks? SocialLinks,
        string? About,
        string? PrivacyPolicy);
}
