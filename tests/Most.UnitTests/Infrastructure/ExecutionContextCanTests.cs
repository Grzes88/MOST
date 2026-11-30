using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Infrastructure.Context;

namespace Most.UnitTests.Infrastructure;

public sealed class ExecutionContextCanTests
{
    private static readonly HashSet<(Area, PermissionAction)> EditorContent =
        [(Area.Content, PermissionAction.View), (Area.Content, PermissionAction.Edit)];

    [Fact]
    public void Member_CanOnlyWhatTheRoleAllows()
    {
        var context = WithUser(isOperator: false);
        context.SetWorkspace(new WorkspaceScope(Guid.CreateVersion7(), "W", WorkspaceRole.Editor), "pl", EditorContent);

        context.Can(Area.Content, PermissionAction.Edit).ShouldBeTrue();
        context.Can(Area.Content, PermissionAction.Delete).ShouldBeFalse();
        context.Can(Area.Members, PermissionAction.View).ShouldBeFalse();
    }

    [Fact]
    public void Member_OutsideWorkspace_CannotAnything()
        => WithUser(isOperator: false).Can(Area.Content, PermissionAction.View).ShouldBeFalse();

    [Fact]
    public void Operator_CanEverything_EvenOutsideWorkspace()
        => WithUser(isOperator: true).Can(Area.Settings, PermissionAction.Delete).ShouldBeTrue();

    [Fact]
    public void WithoutActor_CannotAnything()
        => new ExecutionContextAccessor().Can(Area.Content, PermissionAction.View).ShouldBeFalse();

    private static ExecutionContextAccessor WithUser(bool isOperator)
    {
        var context = new ExecutionContextAccessor();
        context.SetUser(new UserSnapshot(Guid.CreateVersion7(), "Anna", isOperator, null));
        return context;
    }
}
