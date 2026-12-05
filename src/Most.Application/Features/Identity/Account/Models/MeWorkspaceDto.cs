using Most.Core.Enums;

namespace Most.Application.Features.Identity.Account.Models;

/// <summary>A workspace the signed-in user is a member of, with their role there.</summary>
public sealed record MeWorkspaceDto(Guid Id, string Name, string Slug, WorkspaceRole Role, bool IsSuspended);
