using Clon.Cli.Helpers;
using Clon.Daemon.Options;
using System.CommandLine;
using System.Diagnostics;

namespace Clon.Cli.Commands;

internal sealed class StartCommand : ICommand
{
    private readonly DaemonOptions _options;

    public StartCommand(DaemonOptions options)
    {
        _options = options;
    }

    public Command Build()
    {
        var command = new Command("start", "Starts the daemon");
        command.SetAction(_ =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_options.PidFile)!);

            if (ProcessHelper.TryGetDaemonProcess(_options.PidFile, out var existing))
            {
                existing.Dispose();
                Console.WriteLine("Daemon is already running.");
                return;
            }

            if (File.Exists(_options.StopFile))
                File.Delete(_options.StopFile);

            var startInfo = new ProcessStartInfo
            {
                FileName = Environment.ProcessPath,
                Arguments = "daemon",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
            };

            using var process = Process.Start(startInfo);
            if (process is not null)
            {
                process.StandardInput.Close();
                File.WriteAllText(_options.PidFile, process.Id.ToString());
            }
        });

        return command;
    }
}
