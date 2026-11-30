using MediatR;
using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Application.Features.Identity.Account.Models;
using Most.Core.Entities.Identity;
using Most.Core.Exceptions;

namespace Most.Application.Features.Identity.Account.Queries;

public static class GetMe
{
    public sealed record Query : IRequest<MeDto>;

    internal sealed class Handler(IAppDbContext db, IExecutionContext context) : IRequestHandler<Query, MeDto>
    {
        public async Task<MeDto> Handle(Query query, CancellationToken ct)
            => await db.Users
                   .AsNoTracking()
                   .Where(u => u.Id == context.Actor.Id)
                   .Select(MeDto.AsDto)
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException<User>(context.Actor.Id);
    }
}
