using Most.Application.Abstractions;
using Most.Core.Enums;
using Most.Infrastructure.Context;

namespace Most.UnitTests.Application;

public sealed class WorkspaceScopeTests
{
    [Fact]
    public void None_ThrowsOnEveryValue()
    {
        WorkspaceScope.None.IsSet.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => WorkspaceScope.None.Id);
        Should.Throw<InvalidOperationException>(() => WorkspaceScope.None.Name);
        Should.Throw<InvalidOperationException>(() => WorkspaceScope.None.Role);
    }

    [Fact]
    public void Set_ExposesValues()
    {
        var id = Guid.CreateVersion7();

        var scope = new WorkspaceScope(id, "Moja Kuchnia", WorkspaceRole.Editor);

        scope.IsSet.ShouldBeTrue();
        scope.Id.ShouldBe(id);
        scope.Name.ShouldBe("Moja Kuchnia");
        scope.Role.ShouldBe(WorkspaceRole.Editor);
    }

    [Fact]
    public void ExecutionContext_StartsOutsideWorkspace()
        => new ExecutionContextAccessor().Workspace.ShouldBeSameAs(WorkspaceScope.None);
}
