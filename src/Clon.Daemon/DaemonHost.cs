using Clon.Daemon.Logging;
using Clon.Daemon.Options;
using Clon.Daemon.State;
using Clon.Daemon.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Clon.Daemon;

public static class DaemonHost
{
    public static async Task RunAsync(CancellationToken cancellationToken)
    {
        Console.SetOut(TextWriter.Null);
        Console.SetError(TextWriter.Null);

        var builder = Host.CreateApplicationBuilder();

        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddFilter("System", LogLevel.Warning);

        builder.Services.AddSingleton<DaemonOptions>();
        builder.Services.AddSingleton<ILoggerProvider>(sp =>
        {
            var options = sp.GetRequiredService<DaemonOptions>();
            return new DaemonFileLoggerProvider(options.DaemonLogFile);
        });
        builder.Services.AddSingleton<SchedulerState>();
        builder.Services.AddWorkers();

        using var host = builder.Build();
        await host.RunAsync(cancellationToken);
    }
}
