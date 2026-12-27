using Clon.Daemon.Helpers;
using Cronos;
using System.Collections.Concurrent;

namespace Clon.Daemon.State;

public record ScheduledJob(
    string Id,
    CronExpression CronExpression,
    string Command,
    string WorkingDirectory
);

internal sealed class SchedulerState
{
    private readonly Lock _sync = new();
    private PriorityQueue<ScheduledJob, DateTimeOffset> _jobsQueue = new();
    private readonly ConcurrentDictionary<string, int> _runningJobs = new();

    public bool HasRunningJobs => !_runningJobs.IsEmpty;
    public int RunningJobsCount => _runningJobs.Count;
    public IEnumerable<KeyValuePair<string, int>> RunningJobs => _runningJobs;
    public bool TryClaimJob(string id) => _runningJobs.TryAdd(id, 0);
    public void SetProcessId(string id, int processId) => _runningJobs[id] = processId;
    public bool RemoveRunningJob(string id) => _runningJobs.TryRemove(id, out _);

    public void ReplaceAll(IReadOnlyList<ScheduledJob> jobs)
    {
        var utcNow = DateTimeOffset.UtcNow;
        PriorityQueue<ScheduledJob, DateTimeOffset> newQueue = new();

        foreach (var job in jobs)
        {
            var nextRunUtc = CronHelper.GetNextOccurrence(job.CronExpression, utcNow);
            if (!nextRunUtc.HasValue)
                continue;

            newQueue.Enqueue(job, nextRunUtc.Value);
        }

        lock (_sync)
        {
            _jobsQueue = newQueue;
        }
    }

    public IReadOnlyList<ScheduledJob> Dequeue(DateTimeOffset utcNow)
    {
        List<ScheduledJob> jobs = [];

        lock (_sync)
        {
            while (_jobsQueue.TryPeek(out var job, out var currentRunUtc) && job is not null && currentRunUtc <= utcNow)
            {
                _jobsQueue.Dequeue();
                jobs.Add(job);

                var nextRunUtc = CronHelper.GetNextOccurrence(job.CronExpression, utcNow);
                if (!nextRunUtc.HasValue)
                    continue;

                _jobsQueue.Enqueue(job, nextRunUtc.Value);
            }
        }

        return jobs;
    }

    public void Clear()
    {
        lock (_sync)
        {
            _jobsQueue.Clear();
        }
    }
}
