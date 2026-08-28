using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using MvpTemplate.Infrastructure.Data;

namespace MvpTemplate.Infrastructure.Health;

public static class HealthResponseWriter
{
    public static Task WriteReadinessResponseAsync(HttpContext context, HealthReport report)
    {
        HealthMetrics.RecordReadiness(report);
        return WriteResponseAsync(context, report);
    }

    public static async Task WriteResponseAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new { status = entry.Value.Status.ToString() })
        };

        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            response,
            (JsonSerializerOptions?)null,
            context.RequestAborted);
    }
}

public sealed class PostgreSqlHealthCheck(
    AppDbContext dbContext,
    ILogger<PostgreSqlHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("PostgreSQL readiness check failed; dependency is unavailable");
            return HealthCheckResult.Unhealthy();
        }
    }
}

public sealed class RedisHealthCheck(
    IConnectionMultiplexer connection,
    ILogger<RedisHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await connection.GetDatabase().PingAsync().WaitAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Redis readiness check failed; dependency is unavailable");
            return HealthCheckResult.Unhealthy();
        }
    }
}
