using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;

namespace MvpTemplate.E2E.Tests;

[Collection(E2EBackendMutationCollection.Name)]
public sealed class HomePageTests : PageTest
{
    private const string DefaultComposeProject = "mvptemplate-e2e";

    private static string ArtifactDirectory =>
        Environment.GetEnvironmentVariable("PLAYWRIGHT_ARTIFACTS_DIR")
        is { Length: > 0 } configuredDirectory
            ? configuredDirectory
            : Path.Combine(Directory.GetCurrentDirectory(), "TestResults", "playwright");

    private static string FrontendUrl =>
        Environment.GetEnvironmentVariable("E2E_BASE_URL")?.TrimEnd('/')
        is { Length: > 0 } configuredUrl
            ? configuredUrl
            : "http://localhost:3000";

    private static string ComposeProjectName
    {
        get
        {
            var configuredProject = Environment.GetEnvironmentVariable("E2E_COMPOSE_PROJECT")?.Trim();
            var project = string.IsNullOrWhiteSpace(configuredProject)
                ? DefaultComposeProject
                : configuredProject;

            if (!Regex.IsMatch(project, @"\Amvptemplate(?:-[a-z0-9]+)*-e2e\z", RegexOptions.CultureInvariant))
            {
                throw new InvalidOperationException(
                    "E2E_COMPOSE_PROJECT must be an isolated project name matching " +
                    "mvptemplate-*-e2e; refusing to mutate a shared Compose project.");
            }

            return project;
        }
    }

    private static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "docker-compose.yml")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "Could not locate docker-compose.yml from the E2E test directory.");
        }
    }

    private static string? ComposeOverrideFile
    {
        get
        {
            var configuredFile = Environment.GetEnvironmentVariable("E2E_COMPOSE_OVERRIDE_FILE")?.Trim();
            if (string.IsNullOrWhiteSpace(configuredFile))
            {
                return null;
            }

            var fullPath = Path.GetFullPath(configuredFile, RepositoryRoot);
            var repositoryPrefix = Path.GetFullPath(RepositoryRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(repositoryPrefix, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(fullPath))
            {
                throw new InvalidOperationException(
                    "E2E_COMPOSE_OVERRIDE_FILE must reference an existing file inside the repository.");
            }

            return fullPath;
        }
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task HomePage_DisplaysMessageFromBackend()
    {
        await Page.GotoAsync(FrontendUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page.GetByTestId("backend-message"))
            .ToHaveTextAsync("Hello from Backend");
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task FrontendApiProxy_ForwardsRelativeHelloRequestToBackend()
    {
        await Page.GotoAsync(FrontendUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        var result = await Page.EvaluateAsync<JsonElement>("""
            async () => {
                const response = await fetch('/api/hello');
                return { status: response.status, body: await response.json() };
            }
            """);

        Assert.Equal(200, result.GetProperty("status").GetInt32());
        Assert.Equal(
            "Hello from Backend",
            result.GetProperty("body").GetProperty("message").GetString());
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task HomePage_ExposesAccessibleLanguageHeadingAndStatus()
    {
        await Page.GotoAsync(FrontendUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page.Locator("html")).ToHaveAttributeAsync("lang", "en");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 }))
            .ToHaveTextAsync("MvpTemplate");
        await Expect(Page.GetByRole(AriaRole.Status))
            .ToHaveAttributeAsync("aria-live", "polite");
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task HomePage_ShowsUnavailableWhenComposeBackendIsStopped()
    {
        var backendStopped = false;

        try
        {
            await RunComposeAsync("stop", "backend");
            backendStopped = true;

            await Page.GotoAsync(FrontendUrl, new() { WaitUntil = WaitUntilState.NetworkIdle });
            await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });

            var backendMessage = Page.GetByTestId("backend-message");
            await Expect(backendMessage).ToBeVisibleAsync();
            await Expect(backendMessage).ToHaveTextAsync("Backend unavailable");

            var proxyResult = await Page.EvaluateAsync<JsonElement>("""
                async () => {
                    const response = await fetch('/api/hello');
                    return { status: response.status, body: await response.json() };
                }
                """);

            Assert.Equal(502, proxyResult.GetProperty("status").GetInt32());
            Assert.Equal(
                "Backend unavailable",
                proxyResult.GetProperty("body").GetProperty("message").GetString());
        }
        finally
        {
            if (backendStopped)
            {
                await RunComposeAsync("up", "-d", "--no-deps", "--wait", "backend");
            }
        }
    }

    public override BrowserNewContextOptions ContextOptions()
    {
        var videoDirectory = Path.Combine(ArtifactDirectory, "videos");
        Directory.CreateDirectory(videoDirectory);

        return new BrowserNewContextOptions
        {
            RecordVideoDir = videoDirectory
        };
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        Directory.CreateDirectory(ArtifactDirectory);
        await Context.Tracing.StartAsync(new()
        {
            Screenshots = true,
            Snapshots = true,
            Sources = true
        });
    }

    public override async Task DisposeAsync()
    {
        try
        {
            Directory.CreateDirectory(ArtifactDirectory);
            await Page.ScreenshotAsync(new()
            {
                Path = Path.Combine(ArtifactDirectory, $"home-{Guid.NewGuid():N}.png"),
                FullPage = true
            });
        }
        catch (PlaywrightException)
        {
            // Preserve the original test failure when the browser already closed.
        }

        try
        {
            await Context.Tracing.StopAsync(new()
            {
                Path = Path.Combine(ArtifactDirectory, $"home-{Guid.NewGuid():N}.zip")
            });
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    private static async Task RunComposeAsync(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "docker",
            WorkingDirectory = RepositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("compose");
        startInfo.ArgumentList.Add("--project-name");
        startInfo.ArgumentList.Add(ComposeProjectName);
        startInfo.ArgumentList.Add("--file");
        startInfo.ArgumentList.Add("docker-compose.yml");
        startInfo.ArgumentList.Add("--file");
        startInfo.ArgumentList.Add("docker-compose.app.yml");
        if (ComposeOverrideFile is { } overrideFile)
        {
            startInfo.ArgumentList.Add("--file");
            startInfo.ArgumentList.Add(overrideFile);
        }
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("Could not start Docker Compose.");
            }
        }
        catch (Exception exception) when (exception is Win32Exception or FileNotFoundException)
        {
            throw new InvalidOperationException(
                "The E2E offline scenario requires Docker CLI and Compose to be available.",
                exception);
        }

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await outputTask;
        var error = await errorTask;

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Docker Compose command failed with exit code {process.ExitCode}. " +
                $"Output: {output}\nError: {error}");
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class E2EBackendMutationCollection
{
    public const string Name = "E2E backend mutation";
}
