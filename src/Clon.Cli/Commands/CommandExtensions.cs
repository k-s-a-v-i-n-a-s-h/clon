using Microsoft.Extensions.DependencyInjection;
using System.CommandLine;

namespace Clon.Cli.Commands;

internal static class CommandExtensions
{
    public static RootCommand AddCommands(this RootCommand root, IServiceProvider services)
    {
        foreach (var command in services.GetServices<ICommand>())
        {
            root.Add(command.Build());
        }

        return root;
    }

    public static IServiceCollection AddCommands(this IServiceCollection services)
    {
        services.AddSingleton<ICommand, StartCommand>();
        services.AddSingleton<ICommand, DaemonCommand>();
        services.AddSingleton<ICommand, StopCommand>();
        services.AddSingleton<ICommand, StatusCommand>();

        return services;
    }
}

internal interface ICommand
{
    Command Build();
}
