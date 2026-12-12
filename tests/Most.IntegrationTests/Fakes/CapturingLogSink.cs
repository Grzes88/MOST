using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace Most.IntegrationTests.Fakes;

/// <summary>Every log event of the test host (Serilog picks up sinks registered in DI), rendered with its properties.</summary>
public sealed class CapturingLogSink : ILogEventSink
{
    private readonly ConcurrentQueue<string> _events = new();

    public IReadOnlyCollection<string> Events => _events;

    public void Emit(LogEvent logEvent)
    {
        using var text = new StringWriter();
        text.Write(logEvent.RenderMessage());
        foreach (var (name, value) in logEvent.Properties)
        {
            text.Write($" {name}={value}");
        }

        if (logEvent.Exception is not null)
        {
            text.Write($" {logEvent.Exception}");
        }

        _events.Enqueue(text.ToString());
    }
}
