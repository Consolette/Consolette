using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Consolette;

/// <summary>Gives every category of .NET a log with its name.</summary>
[ProviderAlias("Consolette")]
internal sealed class LogBridge(UiLog log, bool fullNames) : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentDictionary<string, Logger> _loggers = new();
    private IExternalScopeProvider? _scopes;

    public ILogger CreateLogger(string categoryName) =>
        _loggers.GetOrAdd(categoryName, name => new Logger(this, log.From(fullNames ? name : name[(name.LastIndexOf('.') + 1)..])));

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    private sealed class Logger(LogBridge bridge, UiLog log) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => bridge._scopes?.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && log.Shows(KindOf(logLevel));

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            if (!IsEnabled(logLevel)) return;
            string text = formatter(state, exception);
            if (text.Length == 0 && exception is null) return;
            var scopes = new ScopeValues();
            bridge._scopes?.ForEachScope(static (scope, all) => all.Add(scope), scopes);
            // The text says the values of the message already, so only a line for programs has them once more with their names.
            var message = state as IReadOnlyList<KeyValuePair<string, object?>>;
            if (message is not null) scopes.AddMessage(message);
            (scopes.Data.Count > 0 ? log.WithData([.. scopes.Data]) : log).Write(KindOf(logLevel), MessageText.Of(text, message), exception, [.. scopes.Values]);
        }

        private static LogKind KindOf(LogLevel level) => level switch
        {
            LogLevel.Trace or LogLevel.Debug => LogKind.Debug,
            LogLevel.Information => LogKind.Info,
            LogLevel.Warning => LogKind.Warning,
            _ => LogKind.Error,
        };
    }
}
