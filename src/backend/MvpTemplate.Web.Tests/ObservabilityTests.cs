using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MvpTemplate.Web.Configuration;
using MvpTemplate.Web.Extensions;
using MvpTemplate.Web.Middleware;
using MvpTemplate.Web.Tests.Infrastructure;
using Serilog.Core;
using Serilog.Context;
using Serilog.Events;
using Serilog;

namespace MvpTemplate.Web.Tests;

public sealed class TelemetryOptionsTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    public void Validate_AllowsSamplingRatioWithinInclusiveRange(double ratio)
    {
        var result = new TelemetryOptionsValidator().Validate(
            Options.DefaultName,
            new TelemetryOptions { TraceSamplingRatio = ratio });

        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Validate_RejectsSamplingRatioOutsideRange(double ratio)
    {
        var result = new TelemetryOptionsValidator().Validate(
            Options.DefaultName,
            new TelemetryOptions { TraceSamplingRatio = ratio });

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("Telemetry:TraceSamplingRatio");
    }
}

public sealed class CorrelationEnrichmentMiddlewareTests
{
    [Fact]
    public async Task Invoke_WithActivity_AddsW3CTraceHeaderAndLogProperties()
    {
        var events = new List<LogEvent>();
        using var logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .WriteTo.Sink(new CollectingSink(events))
            .CreateLogger();

        var context = new DefaultHttpContext();
        using var activity = new Activity("request")
            .SetIdFormat(ActivityIdFormat.W3C)
            .Start();
        var next = new RequestDelegate(_ =>
        {
            logger.Information("request completed");
            return Task.CompletedTask;
        });

        await new CorrelationEnrichmentMiddleware(next).InvokeAsync(context);

        context.Response.Headers["X-Trace-Id"].Single().Should().Be(activity.TraceId.ToHexString());
        events.Should().ContainSingle();
        events[0].Properties["trace_id"].ToString().Should().Be($"\"{activity.TraceId}\"");
        events[0].Properties["span_id"].ToString().Should().Be($"\"{activity.SpanId}\"");
    }

    [Fact]
    public async Task Invoke_WithoutActivity_DoesNotAddTraceHeaderOrTraceProperties()
    {
        var events = new List<LogEvent>();
        using var logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .WriteTo.Sink(new CollectingSink(events))
            .CreateLogger();

        var context = new DefaultHttpContext();
        var next = new RequestDelegate(_ =>
        {
            logger.Information("request completed");
            return Task.CompletedTask;
        });

        await new CorrelationEnrichmentMiddleware(next).InvokeAsync(context);

        context.Response.Headers.Should().NotContainKey("X-Trace-Id");
        events.Should().ContainSingle();
        events[0].Properties.Should().NotContainKey("trace_id");
        events[0].Properties.Should().NotContainKey("span_id");
    }

    private sealed class CollectingSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}

 [Collection(PostgreSqlRedisCollection.Name)]
public sealed class ObservabilityIntegrationTests(PostgreSqlRedisFixture fixture)
{
    [Fact]
    public async Task HelloRequest_ExposesCorrelationHeaderAndMetrics()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var hello = await client.GetAsync("/api/hello");
        var metrics = await client.GetAsync("/metrics");

        hello.StatusCode.Should().Be(HttpStatusCode.OK);
        hello.Headers.GetValues("X-Trace-Id").Single().Should().MatchRegex("^[0-9a-f]{32}$");
        metrics.StatusCode.Should().Be(HttpStatusCode.OK);
        var metricsBody = await metrics.Content.ReadAsStringAsync();
        metricsBody.Should().Contain("http_server_request_duration");
        metricsBody.Should().Contain("dotnet_process_memory_working_set_bytes");

        (await client.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);
        metricsBody = await (await client.GetAsync("/metrics")).Content.ReadAsStringAsync();
        metricsBody.Should().Contain("mvp_health_status");
        metricsBody.Should().Contain("check=\"postgresql\"");
        metricsBody.Should().Contain("check=\"redis\"");
        metricsBody.Should().Contain("check=\"readiness\"");
        metricsBody.Should().Contain("status=\"healthy\"");
    }

    [Fact]
    public async Task MetricsEndpoint_IsNotMappedWhenDisabled()
    {
        using var factory = CreateFactory(config => config["Telemetry:MetricsEnabled"] = "false");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/metrics");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MissingOtlpEndpoint_DoesNotPreventApiStartup()
    {
        using var factory = CreateFactory(config =>
        {
            config["Telemetry:Enabled"] = "true";
            config["Telemetry:OtlpEndpoint"] = null;
        });
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/hello");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public void InvalidSamplingRatio_IsRejectedDuringStartupValidation()
    {
        using var factory = CreateFactory(config => config["Telemetry:TraceSamplingRatio"] = "1.1");

        var action = () => factory.CreateClient();

        action.Should().Throw<Exception>().Which.ToString()
            .Should().Contain("Telemetry:TraceSamplingRatio");
    }

    private MvpTemplateWebApplicationFactory CreateFactory(
        Action<Dictionary<string, string?>>? configure = null)
        => new(fixture, configure);
}

public sealed class RequestLogEnricherTests
{
    [Fact]
    public void Enrich_RequestEvent_UsesOperationalFieldsAndRemovesSensitiveInputs()
    {
        var events = new List<LogEvent>();
        using var logger = new LoggerConfiguration()
            .Enrich.FromLogContext()
            .Enrich.WithProperty("service.name", "MvpTemplate.Web")
            .Enrich.WithProperty("deployment.environment", "Production")
            .Enrich.With<RequestLogEnricher>()
            .WriteTo.Sink(new CollectingSink(events))
            .CreateLogger();
        using var trace = LogContext.PushProperty("trace_id", "0123456789abcdef0123456789abcdef");
        using var span = LogContext.PushProperty("span_id", "0123456789abcdef");

        logger
            .ForContext("RequestMethod", "GET")
            .ForContext("RequestPath", "/api/hello")
            .ForContext("StatusCode", 200)
            .ForContext("Elapsed", 12.5)
            .ForContext("http.route", "api/Hello")
            .ForContext("Authorization", "secret-token")
            .ForContext("Cookie", "secret-cookie")
            .Information("HTTP {http.method} {http.route} responded {http.status_code} in {http.duration_ms} ms");

        events.Should().ContainSingle();
        var requestLog = events[0];
        requestLog.Properties.Keys.Should().Contain(
            [
                "service.name",
                "deployment.environment",
                "http.route",
                "http.status_code",
                "http.duration_ms",
                "trace_id",
                "span_id"
            ]);
        requestLog.Properties.Keys.Should().NotContain("RequestPath");
        requestLog.Properties.Keys.Should().NotContain("Authorization");
        requestLog.Properties.Keys.Should().NotContain("Cookie");
        requestLog.RenderMessage().Should().NotContain("secret-token");
        requestLog.RenderMessage().Should().NotContain("secret-cookie");
    }

    private sealed class CollectingSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}
