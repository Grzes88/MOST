using System.Reflection;
using MediatR;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;
using Most.Application.Common;
using Most.Application.Features.Platform.Health.Models;

namespace Most.Application.Features.Platform.Health.Queries;

public static class GetHealth
{
    public const string DatabaseOk = "OK";
    public const string DatabaseUnavailable = "Unavailable";

    public sealed record Query : IRequest<HealthDto>;

    internal sealed class Handler(IAppDbContext db, IOptions<AppOptions> options) : IRequestHandler<Query, HealthDto>
    {
        private static readonly string Version =
            typeof(GetHealth).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "unknown";

        public async Task<HealthDto> Handle(Query query, CancellationToken ct)
        {
            var canConnect = await db.Database.CanConnectAsync(ct);

            return new HealthDto(options.Value.Name, Version, canConnect ? DatabaseOk : DatabaseUnavailable);
        }
    }
}
