using System.Linq.Expressions;
using Most.Core.Entities.Identity;

namespace Most.Application.Features.Operator.Users.Models;

public sealed record UserListItemDto(Guid Id, string Email, string DisplayName, bool IsOperator, DateTimeOffset CreatedAt)
{
    public static Expression<Func<User, UserListItemDto>> AsDto =>
        u => new UserListItemDto(u.Id, u.Email, u.DisplayName, u.IsOperator, u.CreatedAt);
}
