using Most.Core.Common;

namespace Most.UnitTests.Common;

public sealed class StringExtensionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void MissingOrWhitespaceValue_IsNotSet(string? value)
    {
        value.IsSet().ShouldBeFalse();
        value.IsNotSet().ShouldBeTrue();
    }

    [Theory]
    [InlineData("a")]
    [InlineData(" MOST ")]
    public void ValueWithText_IsSet(string? value)
    {
        value.IsSet().ShouldBeTrue();
        value.IsNotSet().ShouldBeFalse();
    }
}
