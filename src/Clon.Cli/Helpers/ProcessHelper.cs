using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Clon.Cli.Helpers;

internal static class ProcessHelper
{
    public static bool TryGetDaemonProcess(string pidFile, [NotNullWhen(true)] out Process? process)
    {
        process = null;

        int pid;
        try
        {
            if (!File.Exists(pidFile) || !int.TryParse(File.ReadAllText(pidFile), out pid))
                return false;
        }
        catch (IOException)
        {
            return false;
        }

        Process? candidate = null;

        try
        {
            using var current = Process.GetCurrentProcess();
            candidate = Process.GetProcessById(pid);

            if (!candidate.HasExited &&
                candidate.ProcessName.Equals(current.ProcessName, StringComparison.OrdinalIgnoreCase))
            {
                process = candidate;
                return true;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { }

        candidate?.Dispose();
        return false;
    }
}
