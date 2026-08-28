using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MvpTemplate.Infrastructure.Health;
using MvpTemplate.Web.Configuration;
using MvpTemplate.Web.Observability;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace MvpTemplate.Web.Extensions;

public static class ObservabilityExtensions
{
    public static LoggerConfiguration ConfigureApplicationLogging(
        this LoggerConfiguration configuration,
        HostBuilderContext context)
    {
        var telemetry = context.Configuration
            .GetSection(TelemetryOptions.SectionName)
            .Get<TelemetryOptions>() ?? new TelemetryOptions();

        return configuration
            .ReadFrom.Configuration(context.Configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("service.name", telemetry.ServiceName)
            .Enrich.WithProperty("deployment.environment", context.HostingEnvironment.EnvironmentName)
            .Enrich.With<RequestLogEnricher>()
            .WriteTo.Console(new CompactJsonFormatter());
    }

    public static IServiceCollection AddObservability(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSingleton<IValidateOptions<TelemetryOptions>, TelemetryOptionsValidator>();
        services.AddOptions<TelemetryOptions>()
            .BindConfiguration(TelemetryOptions.SectionName)
            .ValidateOnStart();

        var telemetry = configuration
            .GetSection(TelemetryOptions.SectionName)
            .Get<TelemetryOptions>() ?? new TelemetryOptions();

        var openTelemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(telemetry.ServiceName)
                .AddAttributes(
                [
                    new KeyValuePair<string, object>(
                        "deployment.environment",
                        environment.EnvironmentName)
                ]));

        if (telemetry.Enabled)
        {
            openTelemetry.WithTracing(tracing =>
            {
                tracing
                .SetSampler(new ParentBasedSampler(
                    new TraceIdRatioBasedSampler(telemetry.TraceSamplingRatio)))
                .AddAspNetCoreInstrumentation(options => options.RecordException = true)
                .AddHttpClientInstrumentation();

                if (Uri.TryCreate(telemetry.OtlpEndpoint, UriKind.Absolute, out var endpoint))
                {
                    tracing.AddOtlpExporter(options =>
                    {
                        options.Endpoint = endpoint;
                        options.TimeoutMilliseconds = 500;
                    });
                }
            });
        }

        if (telemetry.MetricsEnabled)
        {
            openTelemetry.WithMetrics(metrics =>
            {
                metrics
                .AddMeter(ApplicationMeter.Name)
                .AddMeter(HealthMetrics.MeterName)
                .AddMeter("Microsoft.AspNetCore.Hosting")
                .AddMeter("Microsoft.AspNetCore.Server.Kestrel")
                .AddMeter("System.Net.Http")
                .AddRuntimeInstrumentation()
                .AddProcessInstrumentation()
                .AddPrometheusExporter();

                if (telemetry.Enabled
                    && Uri.TryCreate(telemetry.OtlpEndpoint, UriKind.Absolute, out var endpoint))
                {
                    metrics.AddOtlpExporter(options =>
                    {
                        options.Endpoint = endpoint;
                        options.TimeoutMilliseconds = 500;
                    });
                }
            });
        }

        return services;
    }

    public static WebApplication MapObservability(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IOptions<TelemetryOptions>>().Value.MetricsEnabled)
        {
            app.MapPrometheusScrapingEndpoint("/metrics");
        }

        return app;
    }

}

public sealed class RequestLogEnricher : ILogEventEnricher
{
    private static readonly string[] SensitivePropertyNames =
    [
        "Authorization",
        "Cookie",
        "ConnectionString",
        "Body",
        "Password",
        "RequestHeaders",
        "RequestBody"
    ];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (!logEvent.Properties.ContainsKey("RequestMethod"))
        {
            return;
        }

        AddIfMissing(logEvent, propertyFactory, "http.method", "RequestMethod");
        AddIfMissing(logEvent, propertyFactory, "http.status_code", "StatusCode");

        if (logEvent.Properties.TryGetValue("Elapsed", out var elapsed)
            && elapsed is ScalarValue { Value: IConvertible elapsedValue })
        {
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(
                "http.duration_ms",
                Convert.ToDouble(elapsedValue, CultureInfo.InvariantCulture)));
        }

        logEvent.RemovePropertyIfPresent("RequestMethod");
        logEvent.RemovePropertyIfPresent("RequestPath");
        logEvent.RemovePropertyIfPresent("StatusCode");
        logEvent.RemovePropertyIfPresent("Elapsed");

        foreach (var propertyName in SensitivePropertyNames)
        {
            logEvent.RemovePropertyIfPresent(propertyName);
        }
    }

    private static void AddIfMissing(
        LogEvent logEvent,
        ILogEventPropertyFactory propertyFactory,
        string targetName,
        string sourceName)
    {
        if (logEvent.Properties.TryGetValue(sourceName, out var source))
        {
            logEvent.AddOrUpdateProperty(new LogEventProperty(targetName, source));
        }
    }
}
