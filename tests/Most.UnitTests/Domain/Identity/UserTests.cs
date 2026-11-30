using Most.Core.Entities.Identity;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Domain.Identity;

public sealed class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_NormalizesEmailAndTrimsName()
    {
        var user = User.Create("  Anna.Nowak@Example.COM ", "  Anna Nowak ", isOperator: false, Now);

        user.Id.ShouldNotBe(Guid.Empty);
        user.Email.ShouldBe("anna.nowak@example.com");
        user.DisplayName.ShouldBe("Anna Nowak");
        user.IsOperator.ShouldBeFalse();
        user.PreferredLanguage.ShouldBeNull();
        user.CreatedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutEmail_Throws(string email)
        => Should.Throw<DomainException>(() => User.Create(email, "Anna", false, Now))
            .Code.ShouldBe(IdentityErrors.EmailRequired);

    [Theory]
    [InlineData("A")]
    [InlineData(" A ")]
    public void Create_WithTooShortName_Throws(string displayName)
    {
        var exception = Should.Throw<DomainException>(() => User.Create("a@example.com", displayName, false, Now));

        exception.Code.ShouldBe(IdentityErrors.DisplayNameLength);
        exception.Arguments["MinLength"].ShouldBe(User.DisplayNameMinLength);
        exception.Arguments["MaxLength"].ShouldBe(User.DisplayNameMaxLength);
    }

    [Fact]
    public void Create_WithTooLongName_Throws()
        => Should.Throw<DomainException>(() => User.Create("a@example.com", new string('x', 81), false, Now))
            .Code.ShouldBe(IdentityErrors.DisplayNameLength);

    [Theory]
    [InlineData("EN", "en")]
    [InlineData(" pl ", "pl")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void ChangePreferredLanguage_NormalizesOrClears(string? language, string? expected)
    {
        var user = User.Create("a@example.com", "Anna", false, Now);

        user.ChangePreferredLanguage(language);

        user.PreferredLanguage.ShouldBe(expected);
    }
}
