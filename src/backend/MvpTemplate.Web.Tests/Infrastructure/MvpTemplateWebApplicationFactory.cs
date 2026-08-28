using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MvpTemplate.Web.Tests.Infrastructure;

public sealed class MvpTemplateWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string?> _settings;
    private readonly Action<IServiceCollection>? _configureServices;

    public MvpTemplateWebApplicationFactory(
        PostgreSqlRedisFixture fixture,
        Action<Dictionary<string, string?>>? configure = null,
        Action<IServiceCollection>? configureServices = null)
    {
        _settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = fixture.PostgresConnectionString,
            ["Redis:Enabled"] = "true",
            ["Redis:Required"] = "true",
            ["Redis:Configuration"] = fixture.RedisConnectionString,
            ["Redis:InstanceName"] = fixture.RedisInstanceName,
            ["Redis:ConnectTimeoutMs"] = "500",
            ["Redis:SyncTimeoutMs"] = "500",
            ["Cors:AllowedOrigins:0"] = "https://default.example",
            ["Telemetry:Enabled"] = "false"
        };
        configure?.Invoke(_settings);
        _configureServices = configureServices;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Production);
        foreach (var setting in _settings)
        {
            builder.UseSetting(setting.Key, setting.Value);
        }

        builder.ConfigureTestServices(services => _configureServices?.Invoke(services));
    }
}
