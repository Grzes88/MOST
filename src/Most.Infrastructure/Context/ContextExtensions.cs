using Microsoft.Extensions.DependencyInjection;
using Most.Application.Abstractions;

namespace Most.Infrastructure.Context;

internal static class ContextExtensions
{
    public static IServiceCollection AddExecutionContext(this IServiceCollection services)
    {
        services.AddMemoryCache();

        services.AddScoped<ExecutionContextAccessor>();
        services.AddScoped<IExecutionContext>(sp => sp.GetRequiredService<ExecutionContextAccessor>());

        services.AddScoped<UserContextStore>();
        services.AddScoped<IUserContextCache>(sp => sp.GetRequiredService<UserContextStore>());

        services.AddSingleton<WorkspaceCacheTokens>();
        services.AddScoped<WorkspaceAccessStore>();
        services.AddScoped<IWorkspaceAccessCache>(sp => sp.GetRequiredService<WorkspaceAccessStore>());

        services.AddScoped<DeliveryWorkspaceStore>();

        return services;
    }
}
