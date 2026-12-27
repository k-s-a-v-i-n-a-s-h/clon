using Clon.Daemon.Helpers;
using Clon.Daemon.Options;
using Clon.Daemon.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Clon.Daemon.Workers;

internal sealed class JobScheduler : BackgroundService
{
    private readonly SchedulerState _state;
    private readonly DaemonOptions _options;
    private readonly ILogger<JobScheduler> _logger;
    private volatile bool _isStopping;

    public JobScheduler(SchedulerState state, DaemonOptions options, ILogger<JobScheduler> logger)
    {
        _state = state;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;
            var nextMinute = new DateTime(
                now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc
            ).AddMinutes(1);

            var initialDelay = nextMinute - now;

            if (initialDelay > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(initialDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }

            var jobs = _state.Dequeue(DateTimeOffset.UtcNow);
            foreach (var job in jobs)
            {
                _ = RunJobAsync(job);
            }
        }
    }

    private async Task RunJobAsync(ScheduledJob job)
    {
        if (_isStopping)
            return;

        if (!_state.TryClaimJob(job.Id))
        {
            _logger.LogWarning("Skipping {Id}: job is already running", job.Id);
            return;
        }

        if (_isStopping)
        {
            _state.RemoveRunningJob(job.Id);
            return;
        }

        try
        {
            var isWindows = OperatingSystem.IsWindows();

            var startInfo = new ProcessStartInfo
            {
                FileName = isWindows ? "cmd.exe" : "/bin/sh",
                WorkingDirectory = job.WorkingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            startInfo.ArgumentList.Add(isWindows ? "/c" : "-c");
            startInfo.ArgumentList.Add(job.Command);

            using var process = new Process { StartInfo = startInfo };

            if (!process.Start())
                return;

            _state.SetProcessId(job.Id, process.Id);
            await JobLogFileHelper.CaptureProcessOutputAsync(process, job, _options.MaxLogsPerJob);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to execute: {Id}", job.Id);
        }
        finally
        {
            _state.RemoveRunningJob(job.Id);
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _isStopping = true;

        await base.StopAsync(cancellationToken);

        if (!_state.HasRunningJobs)
            return;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));

        try
        {
            while (_state.HasRunningJobs)
            {
                await Task.Delay(250, timeoutCts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Grace period elapsed with {Count} job(s) still running. Hard killing...", _state.RunningJobsCount);

            foreach (var (jobId, pid) in _state.RunningJobs)
            {
                if (pid <= 0)
                    continue;

                try
                {
                    using var process = Process.GetProcessById(pid);
                    process.Kill(entireProcessTree: true);
                }
                catch (ArgumentException) { }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to kill job {Id} (PID {Pid})", jobId, pid);
                }
            }
        }
    }
}
