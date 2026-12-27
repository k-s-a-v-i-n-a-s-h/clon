using Clon.Daemon.Options;
using Clon.Daemon.State;
using System.Diagnostics;

namespace Clon.Daemon.Helpers;

internal static class JobLogFileHelper
{
    public static async Task CaptureProcessOutputAsync(Process process, ScheduledJob job, int maxLogs)
    {
        var logDir = DaemonOptions.JobLogDir(job.Id);
        Directory.CreateDirectory(logDir);

        var logFilePath = DaemonOptions.JobLogFile(job.Id);

        await using (var writer = new StreamWriter(logFilePath, new FileStreamOptions
        {
            Mode = FileMode.Create,
            Access = FileAccess.Write,
            Share = FileShare.Read,
        })
        { AutoFlush = true })
        {
            using var writeLock = new SemaphoreSlim(1, 1);

            await WriteLineAsync(writer, writeLock, "INF", $"Starting: {job.Command}");

            var stdoutTask = PipeStreamAsync(process.StandardOutput, writer, writeLock, "OUT");
            var stderrTask = PipeStreamAsync(process.StandardError, writer, writeLock, "ERR");

            await Task.WhenAll(stdoutTask, stderrTask);
            await process.WaitForExitAsync();

            await WriteLineAsync(writer, writeLock, "INF", $"Exited with code {process.ExitCode}");
        }

        PruneOldLogs(logDir, maxLogs);
    }

    private static void PruneOldLogs(string logDir, int maxLogs)
    {
        if (maxLogs <= 0)
            return;

        var files = Directory.GetFiles(logDir, "*.log");
        if (files.Length <= maxLogs)
            return;

        Array.Sort(files, StringComparer.Ordinal);
        var toDelete = files.Length - maxLogs;

        for (int i = 0; i < toDelete; i++)
        {
            try
            {
                File.Delete(files[i]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static async Task WriteLineAsync(StreamWriter writer, SemaphoreSlim writeLock, string tag, string message)
    {
        await writeLock.WaitAsync();
        try
        {
            var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz");
            await writer.WriteLineAsync($"{timestamp} [{tag}] {message}");
        }
        finally
        {
            writeLock.Release();
        }
    }

    private static async Task PipeStreamAsync(StreamReader reader, StreamWriter writer, SemaphoreSlim writeLock, string tag)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            await WriteLineAsync(writer, writeLock, tag, line);
        }
    }
}
