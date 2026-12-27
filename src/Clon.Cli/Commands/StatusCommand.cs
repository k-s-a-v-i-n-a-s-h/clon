using Clon.Cli.Helpers;
using Clon.Daemon.Options;
using System.CommandLine;

namespace Clon.Cli.Commands;

internal sealed class StatusCommand : ICommand
{
    private readonly DaemonOptions _options;

    public StatusCommand(DaemonOptions options)
    {
        _options = options;
    }

    public Command Build()
    {
        var command = new Command("status", "Check daemon status");
        command.SetAction(_ =>
        {
            var isRunning = ProcessHelper.TryGetDaemonProcess(_options.PidFile, out var process);
            process?.Dispose();

            Console.WriteLine($"Daemon is {(isRunning ? "running" : "not running")}.");
        });

        return command;
    }
}
