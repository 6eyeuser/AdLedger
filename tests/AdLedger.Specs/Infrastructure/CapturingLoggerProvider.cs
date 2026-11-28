using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace AdLedger.Specs.Infrastructure;

/// <summary>Keeps the API's log messages so a scenario can assert what was logged.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    public static CapturingLoggerProvider Instance { get; } = new();

    public ConcurrentQueue<string> Messages { get; } = new();

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            owner.Messages.Enqueue($"{logLevel}: {formatter(state, exception)}");
        }
    }
}
