using Most.Core.Enums;
using Most.Infrastructure.Context;

namespace Most.UnitTests.Infrastructure;

public sealed class ExecutionContextAccessorTests
{
    [Fact]
    public void WithoutActor_AccessThrows()
    {
        var context = new ExecutionContextAccessor();

        context.HasActor.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => context.Actor);
    }

    [Theory]
    [InlineData(false, ActorKind.User)]
    [InlineData(true, ActorKind.Operator)]
    public void SetUser_KindFollowsOperatorFlag(bool isOperator, ActorKind expected)
    {
        var context = new ExecutionContextAccessor();
        var id = Guid.CreateVersion7();

        context.SetUser(new UserSnapshot(id, "Anna", isOperator, "en"));

        context.HasActor.ShouldBeTrue();
        context.Actor.ShouldBe(new Most.Application.Abstractions.Actor(id, expected, "Anna"));
        context.PreferredLanguage.ShouldBe("en");
    }

    [Fact]
    public void SetSystem_HasSystemActorWithoutLanguage()
    {
        var context = new ExecutionContextAccessor();

        context.SetSystem(Guid.Empty, "System");

        context.Actor.Kind.ShouldBe(ActorKind.System);
        context.PreferredLanguage.ShouldBeNull();
    }

    [Fact]
    public void SetAnonymous_ReplacesOperatorAndCanDoNothing()
    {
        var context = new ExecutionContextAccessor();
        context.SetUser(new UserSnapshot(Guid.CreateVersion7(), "Operator", IsOperator: true, "en"));

        context.SetAnonymous();
        context.SetWorkspace(
            new Most.Application.Abstractions.WorkspaceScope(Guid.CreateVersion7(), "Rondelek", WorkspaceRole.Viewer),
            defaultLanguage: null);

        context.Actor.Kind.ShouldBe(ActorKind.Anonymous);
        context.PreferredLanguage.ShouldBeNull();
        context.Can(Area.Content, PermissionAction.View).ShouldBeFalse();
    }
}
