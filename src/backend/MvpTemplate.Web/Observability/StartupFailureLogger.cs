using Microsoft.Extensions.Hosting;
using Serilog;

namespace MvpTemplate.Web.Observability;

internal static class StartupFailureLogger
{
    public static void Log(Serilog.ILogger logger, Exception exception, string? environmentName)
    {
        if (string.Equals(environmentName, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            logger.Fatal(exception, "Application terminated unexpectedly during startup");
            return;
        }

        logger.Fatal("Application terminated unexpectedly during startup");
    }
}
