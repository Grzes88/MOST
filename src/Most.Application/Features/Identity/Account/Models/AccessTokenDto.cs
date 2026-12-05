using Most.Application.Abstractions;

namespace Most.Application.Features.Identity.Account.Models;

public sealed record AccessTokenDto(string AccessToken, DateTimeOffset ExpiresAt)
{
    public static AccessTokenDto From(AccessToken token) => new(token.Token, token.ExpiresAt);
}
