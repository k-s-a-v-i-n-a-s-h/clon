using Microsoft.Extensions.DependencyInjection;

namespace Clon.Daemon.Workers;

internal static class WorkerExtensions
{
    public static IServiceCollection AddWorkers(this IServiceCollection services)
    {
        services.AddHostedService<FileWatcher>();
        services.AddHostedService<JobScheduler>();
        services.AddHostedService<StopWatcher>();

        return services;
    }
}
