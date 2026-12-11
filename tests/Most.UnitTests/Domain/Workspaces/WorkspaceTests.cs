using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Domain.Workspaces;

public sealed class WorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_NormalizesValues()
    {
        var workspace = Workspace.Create("  Moja Kuchnia ", " Moja-Kuchnia ", "  Gastronomia ", "PL", isDemo: true, Now);

        workspace.Id.ShouldNotBe(Guid.Empty);
        workspace.Name.ShouldBe("Moja Kuchnia");
        workspace.Slug.ShouldBe("moja-kuchnia");
        workspace.Industry.ShouldBe("Gastronomia");
        workspace.DefaultLanguage.ShouldBe("pl");
        workspace.IsDemo.ShouldBeTrue();
        workspace.IsSuspended.ShouldBeFalse();
        workspace.CreatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("operator")]
    [InlineData("Logowanie")]
    [InlineData(" brak-dostepu ")]
    [InlineData("w")]
    [InlineData("sign-in")]
    public void Create_WithReservedSlug_Throws(string slug)
        => Should.Throw<DomainException>(() => Workspace.Create("Moja Kuchnia", slug, null, "pl", false, Now))
            .Code.ShouldBe(WorkspacesErrors.SlugReserved);

    [Fact]
    public void ReservedSlugs_AreValidSlugs_AndContainThePanelPages()
    {
        WorkspaceReservedSlugs.All.ShouldAllBe(slug => Workspace.IsValidSlug(slug));
        string[] required =
        [
            "operator", "konto", "logowanie", "wyloguj", "brak-dostepu", "api", "admin", "panel", "w", "assets", "static",
            "ustawienia", "pomoc", "powiadomienia", "szukaj", "rejestracja", "reset-hasla", "en"
        ];
        required.ShouldAllBe(slug => WorkspaceReservedSlugs.Contains(slug));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("  ab  ")]
    public void Create_WithTooShortName_Throws(string name)
    {
        var exception = Should.Throw<DomainException>(() => Workspace.Create(name, "slug", null, "pl", false, Now));

        exception.Code.ShouldBe(WorkspacesErrors.NameLength);
        exception.Arguments["MinLength"].ShouldBe(Workspace.NameMinLength);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Moja Kuchnia")]
    [InlineData("moja_kuchnia")]
    [InlineData("-moja")]
    [InlineData("moja--kuchnia")]
    [InlineData("kuchnia-")]
    [InlineData("żółw")]
    public void Create_WithInvalidSlug_Throws(string slug)
        => Should.Throw<DomainException>(() => Workspace.Create("Moja Kuchnia", slug, null, "pl", false, Now))
            .Code.ShouldBe(WorkspacesErrors.SlugInvalid);

    [Theory]
    [InlineData("a")]
    [InlineData("moja-kuchnia-2")]
    [InlineData("2026")]
    public void IsValidSlug_AcceptsLowercaseDigitsAndSingleHyphens(string slug)
        => Workspace.IsValidSlug(slug).ShouldBeTrue();

    [Fact]
    public void Create_WithTooLongIndustry_Throws()
        => Should.Throw<DomainException>(() => Workspace.Create("Moja Kuchnia", "slug", new string('x', 81), "pl", false, Now))
            .Code.ShouldBe(WorkspacesErrors.IndustryTooLong);

    [Fact]
    public void Rename_ChangesNameAndClearsEmptyIndustry()
    {
        var workspace = Workspace.Create("Moja Kuchnia", "slug", "Gastronomia", "pl", false, Now);

        workspace.Rename("Kuchnia Mamy", "  ");

        workspace.Name.ShouldBe("Kuchnia Mamy");
        workspace.Industry.ShouldBeNull();
    }

    [Fact]
    public void SuspendAndResume_AreIdempotent()
    {
        var workspace = Workspace.Create("Moja Kuchnia", "slug", null, "pl", false, Now);

        workspace.Suspend();
        workspace.Suspend();
        workspace.IsSuspended.ShouldBeTrue();

        workspace.Resume();
        workspace.Resume();
        workspace.IsSuspended.ShouldBeFalse();
    }

    [Fact]
    public void Membership_CreateAndChangeRole()
    {
        var membership = WorkspaceMembership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), WorkspaceRole.Owner, Now);

        membership.ChangeRole(WorkspaceRole.Viewer, ownersInWorkspace: 2);

        membership.Role.ShouldBe(WorkspaceRole.Viewer);
        membership.RequiresPublishApproval.ShouldBeFalse();
        Should.Throw<ArgumentOutOfRangeException>(() => membership.ChangeRole((WorkspaceRole)99, ownersInWorkspace: 2));
    }
}
