using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Infrastructure.DAL;

namespace Most.Infrastructure.Auth;

/// <summary>
/// Creates the first operator from <see cref="BootstrapOperatorOptions"/> when no operator exists.
/// Idempotent: with an operator in the database it does nothing. Runs after <see cref="DatabaseInitializer"/>.
/// </summary>
internal sealed partial class BootstrapOperator(
    IServiceScopeFactory scopeFactory,
    IOptions<BootstrapOperatorOptions> options,
    ILogger<BootstrapOperator> logger) : IHostedService
{
    private const string DefaultDisplayName = "Operator";

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var bootstrap = options.Value;
        if (bootstrap.Email.IsNotSet() || bootstrap.Password.IsNotSet())
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();

        if (await ((IAppDbContext)db).Users.AnyAsync(u => u.IsOperator, cancellationToken))
        {
            return;
        }

        var identity = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var id = await identity.CreateUserAsync(
            bootstrap.Email,
            bootstrap.DisplayName.IsSet() ? bootstrap.DisplayName : DefaultDisplayName,
            bootstrap.Password,
            isOperator: true,
            cancellationToken);

        LogCreated(logger, id);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Bootstrap operator {UserId} created.")]
    private static partial void LogCreated(ILogger logger, Guid userId);
}
