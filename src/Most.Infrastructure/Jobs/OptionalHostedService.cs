using Microsoft.Extensions.Hosting;

namespace Most.Infrastructure.Jobs;

/// <summary>
/// Starts a hosted service only when <paramref name="enabled"/> says so at start, when the host's configuration is
/// complete (in tests, too). The service itself is created only then.
/// </summary>
internal sealed class OptionalHostedService(Func<bool> enabled, Func<IHostedService> create) : IHostedService, IAsyncDisposable
{
    private IHostedService? service;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!enabled())
        {
            return Task.CompletedTask;
        }

        service = create();
        return service.StartAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken)
        => service?.StopAsync(cancellationToken) ?? Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        switch (service)
        {
            case IAsyncDisposable asyncDisposable:
                await asyncDisposable.DisposeAsync();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }
}
