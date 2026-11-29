using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Core;

public sealed class CustomExceptionTests
{
    [Fact]
    public void AnonymousArguments_AreExposedByName()
    {
        var exception = new DomainException("content.recipe_title_length", new { Max = 80, Field = "title" });

        exception.Code.ShouldBe("content.recipe_title_length");
        exception.Arguments["Max"].ShouldBe(80);
        exception.Arguments["Field"].ShouldBe("title");
    }

    [Fact]
    public void Message_ContainsCodeAndArgumentsForLogs()
        => new DomainException("content.recipe_title_length", new { Max = 80 })
            .Message.ShouldBe("content.recipe_title_length (Max=80)");

    [Fact]
    public void Message_WithoutArguments_IsTheCode()
        => new ForbiddenException().Message.ShouldBe(CommonErrors.Forbidden);

    [Fact]
    public void NotFoundOfT_UsesResourceCodeOfEntityName()
    {
        var exception = new NotFoundException<RecipeIngredient>(7);

        exception.Code.ShouldBe(CommonErrors.NotFound);
        exception.ResourceCode.ShouldBe("resource.recipe_ingredient");
        exception.Arguments["Resource"].ShouldBe(new MessageCode("resource.recipe_ingredient"));
        exception.Arguments["Key"].ShouldBe(7);
    }

    [Fact]
    public void EmptyCode_IsRejected()
        => Should.Throw<ArgumentException>(() => new DomainException(" "));

    private sealed class RecipeIngredient;
}
