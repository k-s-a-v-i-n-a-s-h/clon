namespace Clon.Daemon.Options;

public sealed record DaemonOptions
{
    public static string BaseDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".clon");

    public string PidFile { get; } = Path.Combine(BaseDir, "clon.pid");
    public string StopFile { get; } = Path.Combine(BaseDir, "clon.stop");
    public string DaemonLogFile { get; init; } = Path.Combine(BaseDir, "clon.log");
    public string ConfigFile { get; init; } = Path.Combine(BaseDir, "clontab.json");

    public int MaxLogsPerJob { get; init; } = 20;

    public static string JobLogDir(string jobId) =>
        Path.Combine(BaseDir, "logs", $"{jobId}");

    public static string JobLogFile(string jobId) =>
        Path.Combine(JobLogDir(jobId), $"{DateTimeOffset.UtcNow:yyyyMMddTHHmmssZ}.log");
}
