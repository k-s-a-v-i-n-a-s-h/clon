using Cronos;

namespace Clon.Daemon.Helpers;

internal static class CronHelper
{
    public static CronExpression? Parse(string cronExpression) =>
        CronExpression.Parse(cronExpression);

    public static DateTimeOffset? GetNextOccurrence(CronExpression expression, DateTimeOffset utcNow) =>
        expression.GetNextOccurrence(utcNow, TimeZoneInfo.Utc);
}
