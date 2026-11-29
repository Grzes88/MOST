using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Behaviors;

namespace Most.Application;

public static class Extensions
{
    /// <param name="services">Service collection.</param>
    /// <param name="mediatRLicenseKey">MediatR license key, read by the host from <c>MediatR:LicenseKey</c>.</param>
    public static IServiceCollection AddApplication(this IServiceCollection services, string? mediatRLicenseKey)
    {
        var assembly = typeof(Extensions).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.LicenseKey = mediatRLicenseKey;
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        return services;
    }
}
