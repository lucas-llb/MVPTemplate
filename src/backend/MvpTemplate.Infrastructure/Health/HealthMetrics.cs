using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MvpTemplate.Infrastructure.Health;

/// <summary>
/// Exposes the latest safe health state for dependency and readiness dashboards.
/// Values are one-hot gauges: current status is 1; other statuses are 0.
/// </summary>
public static class HealthMetrics
{
    public const string MeterName = "MvpTemplate.Health";
    public const string MetricName = "mvp_health_status";
    public const string ReadinessCheckName = "readiness";
    public const string PostgreSqlCheckName = "postgresql";
    public const string RedisCheckName = "redis";

    private static readonly string[] StatusNames = ["healthy", "degraded", "unhealthy"];
    private static readonly ConcurrentDictionary<string, HealthStatus> CurrentStatuses = new(
        StringComparer.Ordinal);
    private static readonly Meter Meter = new(MeterName);

    static HealthMetrics()
    {
        Meter.CreateObservableGauge(
            MetricName,
            Observe,
            unit: "status",
            description: "Current health status by check; one active status has value 1.");
    }

    public static void RecordReadiness(HealthReport report)
    {
        foreach (var entry in report.Entries)
        {
            if (entry.Key is PostgreSqlCheckName or RedisCheckName)
            {
                CurrentStatuses[entry.Key] = entry.Value.Status;
            }
        }

        CurrentStatuses[ReadinessCheckName] = report.Status;
    }

    private static IEnumerable<Measurement<double>> Observe()
    {
        foreach (var current in CurrentStatuses.OrderBy(status => status.Key, StringComparer.Ordinal))
        {
            var currentStatus = ToStatusName(current.Value);
            foreach (var status in StatusNames)
            {
                yield return new Measurement<double>(
                    status == currentStatus ? 1 : 0,
                    new KeyValuePair<string, object?>("check", current.Key),
                    new KeyValuePair<string, object?>("status", status));
            }
        }
    }

    private static string ToStatusName(HealthStatus status) => status switch
    {
        HealthStatus.Healthy => "healthy",
        HealthStatus.Degraded => "degraded",
        _ => "unhealthy"
    };
}
