using System.Linq.Expressions;
using Most.Core.Entities.Identity;

namespace Most.Application.Features.Identity.Account.Models;

public sealed record MeDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsOperator,
    string? PreferredLanguage,
    IReadOnlyList<MeWorkspaceDto> Workspaces)
{
    /// <summary>The profile part; the handler fills <see cref="Workspaces"/> from memberships.</summary>
    public static Expression<Func<User, MeDto>> AsDto =>
        u => new MeDto(u.Id, u.Email, u.DisplayName, u.IsOperator, u.PreferredLanguage, Array.Empty<MeWorkspaceDto>());
}
