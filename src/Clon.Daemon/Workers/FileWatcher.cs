using Clon.Daemon.Helpers;
using Clon.Daemon.Options;
using Clon.Daemon.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Clon.Daemon.Workers;

internal sealed class FileWatcher : BackgroundService
{
    private readonly FileSystemWatcher _watcher;
    private readonly SchedulerState _state;
    private readonly ILogger<FileWatcher> _logger;
    private readonly string _configFile;
    private readonly Lock _sync = new();
    private CancellationTokenSource? _debounceCts;
    private readonly SemaphoreSlim _loadGate = new(1, 1);

    public FileWatcher(DaemonOptions options, SchedulerState state, ILogger<FileWatcher> logger)
    {
        _configFile = options.ConfigFile;
        _state = state;
        _logger = logger;

        Directory.CreateDirectory(Path.GetDirectoryName(_configFile)!);
        if (!File.Exists(_configFile))
            File.WriteAllText(_configFile, "[]\n");

        _watcher = new(Path.GetDirectoryName(options.ConfigFile)!, Path.GetFileName(options.ConfigFile))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
        };

        _watcher.Changed += OnConfigSaved;
        _watcher.Renamed += OnConfigSaved;
        _watcher.Created += OnConfigSaved;
        _watcher.Deleted += OnConfigSaved;
    }

    private void OnConfigSaved(object sender, FileSystemEventArgs e)
    {
        if (!string.Equals(e.FullPath, _configFile, StringComparison.OrdinalIgnoreCase))
            return;

        CancellationToken ct;
        lock (_sync)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new();
            ct = _debounceCts.Token;
        }

        _ = LoadConfigAsync(ct, delayMs: 150);
    }

    private async Task LoadConfigAsync(CancellationToken ct, int delayMs = 0)
    {
        try
        {
            if (delayMs > 0)
                await Task.Delay(delayMs, ct);

            await _loadGate.WaitAsync(ct);

            try
            {

                if (!File.Exists(_configFile))
                {
                    _state.Clear();
                    return;
                }

                var bytes = await File.ReadAllBytesAsync(_configFile, ct);

                if (!JsonHelper.TryParse(bytes, out var jobs, out var errorMessage))
                {
                    _logger.LogError("Failed to parse configuration file '{FilePath}': {ErrorMessage}", _configFile, errorMessage);
                    return;
                }

                _state.ReplaceAll(jobs);
            }
            finally
            {
                _loadGate.Release();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reload configuration");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _watcher.EnableRaisingEvents = true;

        try
        {
            await LoadConfigAsync(stoppingToken);
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in File Watcher");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();

        lock (_sync)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = null;
        }

        await base.StopAsync(cancellationToken);
    }
}
