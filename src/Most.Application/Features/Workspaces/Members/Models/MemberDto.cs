using Most.Core.Enums;

namespace Most.Application.Features.Workspaces.Members.Models;

/// <param name="Id">The membership id (used in member routes).</param>
public sealed record MemberDto(
    Guid Id,
    Guid UserId,
    string Email,
    string DisplayName,
    WorkspaceRole Role,
    bool RequiresPublishApproval,
    DateTimeOffset CreatedAt);
