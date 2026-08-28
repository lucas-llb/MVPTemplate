using MvpTemplate.Infrastructure;
using MvpTemplate.Infrastructure.Health;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using MvpTemplate.Web.Configuration;
using MvpTemplate.Web.Extensions;
using MvpTemplate.Web.Middleware;
using MvpTemplate.Web.Observability;
using Serilog;
using Serilog.Formatting.Compact;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console(new CompactJsonFormatter())
    .CreateLogger();

var environmentName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
    ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
    ?? Environments.Production;

try
{
    var builder = WebApplication.CreateBuilder(args);
    environmentName = builder.Environment.EnvironmentName;

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration
            .ReadFrom.Services(services)
            .ConfigureApplicationLogging(context));

    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddObservability(builder.Configuration, builder.Environment);

    builder.Services.AddSingleton<IValidateOptions<CorsOptions>, CorsOptionsValidator>();
    builder.Services.AddOptions<CorsOptions>()
        .BindConfiguration(CorsOptions.SectionName)
        .ValidateOnStart();
    builder.Services.AddSingleton<IValidateOptions<RateLimitingOptions>, RateLimitingOptionsValidator>();
    builder.Services.AddOptions<RateLimitingOptions>()
        .BindConfiguration(RateLimitingOptions.SectionName)
        .ValidateOnStart();

    builder.Services.AddCors(options => options.AddPolicy("ConfiguredCors", policy =>
    {
        var corsOptions = builder.Configuration
            .GetSection(CorsOptions.SectionName)
            .Get<CorsOptions>() ?? new CorsOptions();

        policy.WithOrigins(corsOptions.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    }));

    builder.Services.AddRateLimiter(options =>
    {
        var rateLimitingOptions = builder.Configuration
            .GetSection(RateLimitingOptions.SectionName)
            .Get<RateLimitingOptions>() ?? new RateLimitingOptions();

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = static async (context, cancellationToken) =>
        {
            var retryAfter = context.Lease.TryGetMetadata(
                MetadataName.RetryAfter,
                out TimeSpan retryAfterValue)
                ? Math.Max(1, (int)Math.Ceiling(retryAfterValue.TotalSeconds))
                : 1;
            context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
            await Task.CompletedTask;
        };
        options.AddPolicy("Api", context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitingOptions.PermitLimit,
                Window = TimeSpan.FromSeconds(rateLimitingOptions.WindowSeconds),
                QueueLimit = rateLimitingOptions.QueueLimit,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true
            }));
    });
    builder.Services.AddHealthChecks();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    var app = builder.Build();

    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseExceptionHandler();
    app.UseMiddleware<CorrelationEnrichmentMiddleware>();
    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate =
            "HTTP {http.method} {http.route} responded {http.status_code} in {http.duration_ms} ms";
        options.EnrichDiagnosticContext = static (diagnosticContext, httpContext) =>
        {
            var route = httpContext.GetEndpoint()?.Metadata.GetMetadata<RouteEndpoint>()
                ?.RoutePattern.RawText ?? "unmatched";
            diagnosticContext.Set("http.route", route);
        };
    });

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();
    app.UseRouting();
    app.UseCors("ConfiguredCors");
    app.UseRateLimiter();
    app.UseAuthorization();
    app.MapControllers().RequireRateLimiting("Api");
    app.MapHealthChecks("/health/live", new HealthCheckOptions
    {
        Predicate = _ => false,
        ResponseWriter = HealthResponseWriter.WriteResponseAsync,
        ResultStatusCodes =
        {
            [HealthStatus.Healthy] = StatusCodes.Status200OK,
            [HealthStatus.Degraded] = StatusCodes.Status200OK,
            [HealthStatus.Unhealthy] = StatusCodes.Status200OK
        }
    });
    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready"),
        ResponseWriter = HealthResponseWriter.WriteReadinessResponseAsync,
        ResultStatusCodes =
        {
            [HealthStatus.Healthy] = StatusCodes.Status200OK,
            [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
            [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
        }
    });
    app.MapObservability();
    app.Run();
}
catch (Exception ex)
{
    StartupFailureLogger.Log(Log.Logger, ex, environmentName);
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
