using Clon.Daemon;
using System.CommandLine;

namespace Clon.Cli.Commands;

internal sealed class DaemonCommand : ICommand
{
    public Command Build()
    {
        var command = new Command("daemon") { Hidden = true };
        command.SetAction(async (_, ct) => await DaemonHost.RunAsync(ct));
        return command;
    }
}
