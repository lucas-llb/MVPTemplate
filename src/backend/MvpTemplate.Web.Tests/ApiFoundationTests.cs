using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MvpTemplate.Domain.Interfaces;
using MvpTemplate.Web.Configuration;
using MvpTemplate.Web.Middleware;
using MvpTemplate.Web.Observability;
using MvpTemplate.Web.Tests.Infrastructure;
using Serilog.Core;
using Serilog.Events;
using SerilogConfiguration = Serilog.LoggerConfiguration;
using CorsConfigurationOptions = MvpTemplate.Web.Configuration.CorsOptions;

namespace MvpTemplate.Web.Tests;

public class ApiFoundationOptionsTests
{
    [Fact]
    public void CorsOptions_DefaultToClosedCors()
    {
        var options = new CorsConfigurationOptions();

        options.AllowedOrigins.Should().BeEmpty();
    }

    [Fact]
    public void RateLimitingOptions_HaveTheDocumentedDefaults()
    {
        var options = new RateLimitingOptions();

        options.PermitLimit.Should().Be(100);
        options.WindowSeconds.Should().Be(60);
        options.QueueLimit.Should().Be(0);
    }
}

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task HandleAsync_InProduction_LogsSanitizedFailureWithoutExceptionObject()
    {
        var context = CreateContext("production-trace");
        var capturedExceptions = new List<Exception?>();
        using var loggerFactory = LoggerFactory.Create(logging =>
            logging.AddProvider(new CapturingLoggerProvider(capturedExceptions)));
        var handler = new GlobalExceptionHandler(
            new TestHostEnvironment(Environments.Production),
            loggerFactory.CreateLogger<GlobalExceptionHandler>());

        await handler.TryHandleAsync(context, new InvalidOperationException("secret stack detail"), CancellationToken.None);

        capturedExceptions.Should().ContainSingle().Which.Should().BeNull();
    }

    [Fact]
    public async Task HandleAsync_InProduction_HidesExceptionDetailsAndPreservesTraceId()
    {
        var context = CreateContext("production-trace");
        var handler = new GlobalExceptionHandler(
            new TestHostEnvironment(Environments.Production),
            NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("secret stack detail"), CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        var problem = await ReadProblemDetailsAsync(context);
        problem.RootElement.GetProperty("status").GetInt32().Should().Be(500);
        problem.RootElement.GetProperty("detail").GetString().Should().NotContain("secret stack detail");
        problem.RootElement.GetProperty("detail").GetString().Should().NotContain(" at ");
        problem.RootElement.GetProperty("instance").GetString().Should().Be("/api/failure");
        problem.RootElement.GetProperty("traceId").GetString().Should().Be("production-trace");
    }

    [Fact]
    public async Task HandleAsync_InDevelopment_IncludesExceptionDetails()
    {
        var context = CreateContext("development-trace");
        var handler = new GlobalExceptionHandler(
            new TestHostEnvironment(Environments.Development),
            NullLogger<GlobalExceptionHandler>.Instance);

        await handler.TryHandleAsync(context, new InvalidOperationException("development detail"), CancellationToken.None);

        var problem = await ReadProblemDetailsAsync(context);
        problem.RootElement.GetProperty("detail").GetString().Should().Contain("development detail");
    }

    private static DefaultHttpContext CreateContext(string traceIdentifier)
    {
        var context = new DefaultHttpContext
        {
            TraceIdentifier = traceIdentifier
        };
        context.Request.Path = "/api/failure";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<JsonDocument> ReadProblemDetailsAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        return await JsonDocument.ParseAsync(context.Response.Body);
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;

        public string ApplicationName { get; set; } = "MvpTemplate.Web.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class CapturingLoggerProvider(List<Exception?> capturedExceptions) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(capturedExceptions);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(List<Exception?> capturedExceptions) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => capturedExceptions.Add(exception);
    }
}

public sealed class StartupFailureLoggerTests
{
    [Fact]
    public void Production_LogsSanitizedFailureWithoutExceptionObject()
    {
        var events = new List<LogEvent>();
        using var logger = new SerilogConfiguration()
            .WriteTo.Sink(new CollectingSink(events))
            .CreateLogger();

        StartupFailureLogger.Log(
            logger,
            new InvalidOperationException("secret startup detail"),
            Environments.Production);

        events.Should().ContainSingle();
        events[0].Exception.Should().BeNull();
        events[0].RenderMessage().Should().NotContain("secret startup detail");
    }

    [Fact]
    public void Development_AttachesExceptionForStartupDiagnostics()
    {
        var events = new List<LogEvent>();
        using var logger = new SerilogConfiguration()
            .WriteTo.Sink(new CollectingSink(events))
            .CreateLogger();
        var exception = new InvalidOperationException("development startup detail");

        StartupFailureLogger.Log(logger, exception, Environments.Development);

        events.Should().ContainSingle();
        events[0].Exception.Should().BeSameAs(exception);
    }

    private sealed class CollectingSink(List<LogEvent> events) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => events.Add(logEvent);
    }
}

 [Collection(PostgreSqlRedisCollection.Name)]
public sealed class ApiFoundationIntegrationTests(PostgreSqlRedisFixture fixture)
{
    [Fact]
    public async Task GetHello_PreservesTheExistingContractAndSecurityHeaders()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/hello");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString()
            .Should().Be("Hello from Backend");
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle("nosniff");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle("strict-origin-when-cross-origin");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle("DENY");
        response.Headers.GetValues("Strict-Transport-Security").Should().ContainSingle();
    }

    [Fact]
    public async Task ConfiguredOrigin_IsAllowedByCorsPreflight()
    {
        using var factory = CreateFactory(config => config["Cors:AllowedOrigins:0"] = "https://trusted.example");
        factory.Services.GetRequiredService<IConfiguration>()["Cors:AllowedOrigins:0"]
            .Should().Be("https://trusted.example");
        factory.Services.GetRequiredService<IOptions<CorsConfigurationOptions>>().Value.AllowedOrigins
            .Should().ContainSingle("https://trusted.example");
        var policy = await factory.Services.GetRequiredService<ICorsPolicyProvider>()
            .GetPolicyAsync(new DefaultHttpContext(), "ConfiguredCors");
        policy!.Origins.Should().ContainSingle("https://trusted.example");
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/hello");
        request.Headers.Add("Origin", "https://trusted.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await factory.CreateClient().SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        response.Headers.Contains("Access-Control-Allow-Origin")
            .Should().BeTrue(response.Headers.ToString());
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle("https://trusted.example");
    }

    [Fact]
    public async Task UnconfiguredOrigin_IsRejectedByCorsPreflight()
    {
        using var factory = CreateFactory(config => config["Cors:AllowedOrigins:0"] = "https://trusted.example");
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/hello");
        request.Headers.Add("Origin", "https://untrusted.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await factory.CreateClient().SendAsync(request);

        response.Headers.Should().NotContainKey("Access-Control-Allow-Origin");
    }

    [Fact]
    public async Task UnexpectedHttpFailure_ReturnsSafeProblemDetailsAndCorrelation()
    {
        using var factory = CreateFactory(configureServices: services =>
        {
            services.RemoveAll<ICacheService>();
            services.AddSingleton<ICacheService, ThrowingCacheService>();
        });
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/hello");
        var body = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(body);

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
            response.Headers.GetValues("X-Trace-Id").Single().Should().MatchRegex("^[0-9a-f]{32}$");
            problem.RootElement.GetProperty("status").GetInt32().Should().Be(500);
            problem.RootElement.GetProperty("instance").GetString().Should().Be("/api/hello");
            problem.RootElement.GetProperty("traceId").GetString().Should().NotBeNullOrWhiteSpace();
            body.Should().NotContain("secret stack detail");
            body.Should().NotContain("InvalidOperationException");
        }
    }

    [Fact]
    public async Task ApiRateLimit_DoesNotApplyToHealthEndpoint()
    {
        using var factory = CreateFactory(config => config["RateLimiting:PermitLimit"] = "1");
        factory.Services.GetRequiredService<IConfiguration>()["RateLimiting:PermitLimit"]
            .Should().Be("1");
        factory.Services.GetRequiredService<IOptions<RateLimitingOptions>>().Value.PermitLimit.Should().Be(1);
        using var client = factory.CreateClient();

        (await client.GetAsync("/api/hello")).StatusCode.Should().Be(HttpStatusCode.OK);
        var limitedResponse = await client.GetAsync("/api/hello");
        limitedResponse.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        limitedResponse.Headers.GetValues("Retry-After").Should().ContainSingle();

        (await client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("RateLimiting:PermitLimit", "0", "RateLimiting:PermitLimit")]
    [InlineData("RateLimiting:WindowSeconds", "0", "RateLimiting:WindowSeconds")]
    [InlineData("RateLimiting:QueueLimit", "-1", "RateLimiting:QueueLimit")]
    [InlineData("Cors:AllowedOrigins:0", "", "Cors:AllowedOrigins")]
    public void InvalidConfiguration_IsRejectedByStartupValidation(
        string key,
        string value,
        string expectedMessage)
    {
        using var factory = CreateFactory(config => config[key] = value);

        var action = () => factory.CreateClient();

        action.Should().Throw<Exception>().Which.ToString().Should().Contain(expectedMessage);
    }

    private MvpTemplateWebApplicationFactory CreateFactory(
        Action<Dictionary<string, string?>>? configure = null,
        Action<IServiceCollection>? configureServices = null)
        => new(fixture, configure, configureServices);

    private sealed class ThrowingCacheService : ICacheService
    {
        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
            => Task.FromException<T?>(new InvalidOperationException("secret stack detail"));

        public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
            => Task.FromException(new InvalidOperationException("secret stack detail"));

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
            => Task.FromException(new InvalidOperationException("secret stack detail"));
    }
}
