using System.Reflection;
using Most.Api.Controllers.Platform;
using Most.Application;
using Most.Core.Exceptions;
using Most.Infrastructure.DAL;

namespace Most.ArchitectureTests;

internal static class ArchitectureAssemblies
{
    public static readonly Assembly Core = typeof(CustomException).Assembly;
    public static readonly Assembly Application = typeof(Extensions).Assembly;
    public static readonly Assembly Infrastructure = typeof(MostDbContext).Assembly;
    public static readonly Assembly Api = typeof(HealthController).Assembly;

    public static readonly Assembly[] All = [Core, Application, Infrastructure, Api];
}
