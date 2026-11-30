using Most.Core.Entities.Workspaces;
using Most.Core.Enums;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.UnitTests.Domain.Workspaces;

public sealed class LastOwnerTests
{
    private static WorkspaceMembership Member(WorkspaceRole role)
        => WorkspaceMembership.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), role, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(WorkspaceRole.Editor)]
    [InlineData(WorkspaceRole.Viewer)]
    public void LastOwner_CannotBeDemoted(WorkspaceRole newRole)
    {
        var owner = Member(WorkspaceRole.Owner);

        Should.Throw<DomainException>(() => owner.ChangeRole(newRole, ownersInWorkspace: 1)).Code.ShouldBe(WorkspacesErrors.LastOwner);
        owner.Role.ShouldBe(WorkspaceRole.Owner);
    }

    [Fact]
    public void OneOfTwoOwners_CanBeDemoted()
    {
        var owner = Member(WorkspaceRole.Owner);

        owner.ChangeRole(WorkspaceRole.Editor, ownersInWorkspace: 2);

        owner.Role.ShouldBe(WorkspaceRole.Editor);
    }

    [Fact]
    public void LastOwner_CanStayOwner()
    {
        var owner = Member(WorkspaceRole.Owner);

        owner.ChangeRole(WorkspaceRole.Owner, ownersInWorkspace: 1);

        owner.Role.ShouldBe(WorkspaceRole.Owner);
    }

    [Fact]
    public void LastOwner_CannotBeRemoved()
        => Should.Throw<DomainException>(() => Member(WorkspaceRole.Owner).EnsureCanBeRemoved(ownersInWorkspace: 1))
            .Code.ShouldBe(WorkspacesErrors.LastOwner);

    [Fact]
    public void NonOwner_CanBeChangedAndRemoved_WhateverTheOwnerCount()
    {
        var editor = Member(WorkspaceRole.Editor);

        editor.EnsureCanBeRemoved(ownersInWorkspace: 1);
        editor.ChangeRole(WorkspaceRole.Viewer, ownersInWorkspace: 1);

        editor.Role.ShouldBe(WorkspaceRole.Viewer);
    }
}
