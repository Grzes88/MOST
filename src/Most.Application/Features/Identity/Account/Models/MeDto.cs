using System.Linq.Expressions;
using Most.Core.Entities.Identity;

namespace Most.Application.Features.Identity.Account.Models;

public sealed record MeDto(Guid Id, string Email, string DisplayName, bool IsOperator, string? PreferredLanguage)
{
    public static Expression<Func<User, MeDto>> AsDto =>
        u => new MeDto(u.Id, u.Email, u.DisplayName, u.IsOperator, u.PreferredLanguage);
}
