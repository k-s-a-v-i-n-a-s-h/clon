using Clon.Cli.Helpers;
using Clon.Daemon.Options;
using System.CommandLine;

namespace Clon.Cli.Commands;

internal sealed class StopCommand : ICommand
{
    private readonly DaemonOptions _options;

    public StopCommand(DaemonOptions options)
    {
        _options = options;
    }

    public Command Build()
    {
        var command = new Command("stop", "Stops the daemon");
        command.SetAction(async (_, ct) =>
        {
            if (!File.Exists(_options.PidFile))
            {
                Console.WriteLine("Daemon is not running.");
                return;
            }

            if (!ProcessHelper.TryGetDaemonProcess(_options.PidFile, out var process))
            {
                Console.WriteLine("Daemon is not running.");

                if (File.Exists(_options.StopFile)) File.Delete(_options.StopFile);
                if (File.Exists(_options.PidFile)) File.Delete(_options.PidFile);

                return;
            }

            using (process)
            {
                File.WriteAllText(_options.StopFile, string.Empty);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(25));

                try
                {
                    await process.WaitForExitAsync(cts.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                }
            }

            File.Delete(_options.StopFile);
            File.Delete(_options.PidFile);
        });

        return command;
    }
}
