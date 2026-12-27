using Clon.Daemon.State;
using Cronos;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Clon.Daemon.Helpers;

public record JsonPayload(
    string Id,
    string CronExpression,
    string Command,
    string? WorkingDirectory = null
);

[JsonSerializable(typeof(JsonPayload[]))]
[JsonSourceGenerationOptions(RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
internal partial class JsonPayloadContext : JsonSerializerContext { }

internal static class JsonHelper
{
    public static bool TryParse(byte[] bytes, out IReadOnlyList<ScheduledJob> jobs, out string errorMessage)
    {
        List<ScheduledJob> parsedJobs = [];
        errorMessage = string.Empty;
        jobs = [];

        JsonPayload[]? payload;

        try
        {
            payload = JsonSerializer.Deserialize(bytes, JsonPayloadContext.Default.JsonPayloadArray);
        }
        catch (JsonException ex)
        {
            errorMessage = $"Invalid JSON format: {ex.Message}";
            return false;
        }

        if (payload is null)
        {
            errorMessage = "JSON payload cannot be null; expected an array of jobs.";
            return false;
        }

        HashSet<string> uniqueIds = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < payload.Length; i++)
        {
            var job = payload[i];

            if (job is null)
            {
                errorMessage = $"Job entry at index {i} cannot be null.";
                return false;
            }

            var id = job.Id.Trim();

            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                errorMessage = $"Job at index {i} must have a non-empty Id.";
                return false;
            }

            if (!uniqueIds.Add(id))
            {
                errorMessage = $"Duplicate job Id '{id}' found; job Ids must be unique.";
                return false;
            }

            CronExpression cronExpression;
            try { cronExpression = CronHelper.Parse(job.CronExpression)!; }
            catch (CronFormatException)
            {
                errorMessage = $"Job '{id}' has an invalid cron expression '{job.CronExpression}'.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(job.Command) || job.Command.Contains('\0'))
            {
                errorMessage = $"Job '{id}' has an empty command or contains invalid null characters.";
                return false;
            }

            var workingDirectory = string.IsNullOrWhiteSpace(job.WorkingDirectory?.Trim())
                ? Directory.GetCurrentDirectory()
                : job.WorkingDirectory.Trim();

            if (!Directory.Exists(workingDirectory))
            {
                errorMessage = $"Working directory '{workingDirectory}' for job '{id}' does not exist.";
                return false;
            }

            parsedJobs.Add(new(id, cronExpression, job.Command, workingDirectory));
        }

        jobs = parsedJobs;
        return true;
    }
}
