using System.Diagnostics.Metrics;
using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MvpTemplate.Infrastructure.Health;

namespace MvpTemplate.Web.Tests;

public sealed class HealthMetricsTests
{
    [Fact]
    public void RecordReadiness_EmitsStableStatusMetricsForReadinessAndDependencies()
    {
        var measurements = new List<HealthMetricMeasurement>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == HealthMetrics.MeterName)
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            }
        };
        listener.SetMeasurementEventCallback<double>((instrument, measurement, tags, _) =>
        {
            var values = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value?.ToString());
            measurements.Add(new HealthMetricMeasurement(
                instrument.Name,
                values["check"]!,
                values["status"]!,
                measurement));
        });
        listener.Start();

        HealthMetrics.RecordReadiness(new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["postgresql"] = new HealthReportEntry(
                    HealthStatus.Healthy,
                    null,
                    TimeSpan.Zero,
                    null,
                    new Dictionary<string, object>()),
                ["redis"] = new HealthReportEntry(
                    HealthStatus.Unhealthy,
                    null,
                    TimeSpan.Zero,
                    null,
                    new Dictionary<string, object>())
            },
            TimeSpan.Zero));

        listener.RecordObservableInstruments();

        measurements.Should().Contain(new HealthMetricMeasurement(
            HealthMetrics.MetricName, "postgresql", "healthy", 1));
        measurements.Should().Contain(new HealthMetricMeasurement(
            HealthMetrics.MetricName, "postgresql", "unhealthy", 0));
        measurements.Should().Contain(new HealthMetricMeasurement(
            HealthMetrics.MetricName, "redis", "unhealthy", 1));
        measurements.Should().Contain(new HealthMetricMeasurement(
            HealthMetrics.MetricName, "readiness", "unhealthy", 1));
    }

    private sealed record HealthMetricMeasurement(
        string Name,
        string Check,
        string Status,
        double Value);
}
