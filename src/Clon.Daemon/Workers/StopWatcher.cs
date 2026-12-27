using Clon.Daemon.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Clon.Daemon.Workers;

internal sealed class StopWatcher : BackgroundService
{
    private readonly DaemonOptions _options;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<StopWatcher> _logger;

    public StopWatcher(DaemonOptions options, IHostApplicationLifetime lifetime, ILogger<StopWatcher> logger)
    {
        _options = options;
        _lifetime = lifetime;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                if (!File.Exists(_options.StopFile))
                    continue;

                _logger.LogInformation("Stop signal received.");
                _lifetime.StopApplication();
                return;
            }
        }
        catch (OperationCanceledException) { }
    }
}
