using FluentValidation;
using MediatR;
using Most.Application.Behaviors;
using Most.Core.Errors;

namespace Most.UnitTests.Application;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task InvalidRequest_ThrowsValidationException_AndSkipsHandler()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);
        var handlerCalled = false;

        var exception = await Should.ThrowAsync<ValidationException>(() => behavior.Handle(
            new TestRequest(string.Empty),
            _ =>
            {
                handlerCalled = true;
                return Task.FromResult("ok");
            },
            CancellationToken.None));

        handlerCalled.ShouldBeFalse();
        var failure = exception.Errors.ShouldHaveSingleItem();
        failure.PropertyName.ShouldBe(nameof(TestRequest.Name));
        failure.ErrorCode.ShouldBe(CommonErrors.PageInvalid);
    }

    [Fact]
    public async Task ValidRequest_CallsHandler()
    {
        var behavior = new ValidationBehavior<TestRequest, string>([new TestRequestValidator()]);

        var result = await behavior.Handle(new TestRequest("MOST"), _ => Task.FromResult("ok"), CancellationToken.None);

        result.ShouldBe("ok");
    }

    public sealed record TestRequest(string Name) : IRequest<string>;

    private sealed class TestRequestValidator : AbstractValidator<TestRequest>
    {
        public TestRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithErrorCode(CommonErrors.PageInvalid);
        }
    }
}
