using Microsoft.Extensions.Logging;

namespace Clon.Daemon.Logging;

internal sealed class DaemonFileLoggerProvider : ILoggerProvider
{
    private readonly StreamWriter _writer;
    private readonly Lock _sync = new();
    private volatile bool _disposed;

    public DaemonFileLoggerProvider(string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        _writer = new(filePath, new FileStreamOptions
        {
            Mode = FileMode.Append,
            Access = FileAccess.Write,
            Share = FileShare.ReadWrite,
        })
        { AutoFlush = true };
    }

    public ILogger CreateLogger(string categoryName)
    {
        var lastDot = categoryName.LastIndexOf('.');
        var shortCategory = lastDot >= 0 ? categoryName[(lastDot + 1)..] : categoryName;
        return new FileLogger(this, shortCategory);
    }

    private void Write(LogLevel logLevel, string category, string message, Exception? exception)
    {
        var tag = logLevel switch
        {
            LogLevel.Trace => "TRC",
            LogLevel.Debug => "DBG",
            LogLevel.Information => "INF",
            LogLevel.Warning => "WRN",
            LogLevel.Error => "ERR",
            LogLevel.Critical => "CRT",
            _ => "INF"
        };

        var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz");

        lock (_sync)
        {
            if (_disposed)
                return;

            _writer.WriteLine($"{timestamp} [{tag}] [{category}] {message}");

            if (exception is not null)
                _writer.WriteLine(exception);
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;
            _writer.Dispose();
        }
    }

    private sealed class FileLogger : ILogger
    {
        private readonly DaemonFileLoggerProvider _provider;
        private readonly string _category;

        public FileLogger(DaemonFileLoggerProvider provider, string category)
        {
            _provider = provider;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            _provider.Write(logLevel, _category, formatter(state, exception), exception);
        }
    }
}
