using System.Text.RegularExpressions;
using FluentAssertions;

namespace MvpTemplate.Web.Tests;

public sealed class WorkflowContractTests
{
    [Fact]
    public void Ci_PreservesRequiredChecksFailureArtifactsAndSecurityThresholds()
    {
        var workflow = ReadRepositoryFile(".github/workflows/ci.yml");

        workflow.Should().Contain("pull_request:");
        workflow.Should().Contain("workflow_dispatch:");
        workflow.Should().Contain("branches:\n      - main");
        foreach (var job in new[] { "backend", "frontend", "integration", "e2e", "security" })
        {
            workflow.Should().Contain($"\n  {job}:\n");
        }

        foreach (var artifact in new[]
                 {
                     "backend-test-results", "backend-coverage", "frontend-coverage",
                     "e2e-results", "compose-logs", "security-reports"
                 })
        {
            workflow.Should().Contain($"name: {artifact}");
        }

        workflow.Should().Contain("if: failure()");
        workflow.Should().Contain("if: always()");
        workflow.Should().NotContain("continue-on-error: true");
        workflow.Should().Contain("E2E_COMPOSE_PROJECT: mvptemplate-ci-e2e");
        workflow.Should().Contain("docker compose -p \"$E2E_COMPOSE_PROJECT\" -f docker-compose.yml -f docker-compose.app.yml up -d --build --wait");
        workflow.Should().NotContain("down -v");
        workflow.Should().Contain("if ($nugetStatus.highOrCritical -gt 0)");
        workflow.Should().Contain("if ($npmStatus.high -gt 0 -or $npmStatus.critical -gt 0)");
        workflow.Should().NotContain("${{ secrets.");
    }

    [Fact]
    public void Ci_EnforcesBackendCoberturaLineCoverageThreshold()
    {
        var workflow = ReadRepositoryFile(".github/workflows/ci.yml");

        workflow.Should().Contain("- name: enforceBackendCoverageThreshold");
        workflow.Should().Contain("shell: pwsh");
        workflow.Should().Contain("TestResults/backend");
        workflow.Should().Contain("coverage.cobertura.xml");
        workflow.Should().Contain("$minimumLineCoveragePercent = 70");
        workflow.Should().Contain("lines-covered");
        workflow.Should().Contain("lines-valid");
        workflow.Should().Contain("if ($coveragePercent -lt $minimumLineCoveragePercent)");
        workflow.Should().Contain("if ($coverageFiles.Count -eq 0)");

        var testStepIndex = workflow.IndexOf("- name: testBackendWithCoverage", StringComparison.Ordinal);
        var enforcementStepIndex = workflow.IndexOf("- name: enforceBackendCoverageThreshold", StringComparison.Ordinal);

        testStepIndex.Should().BeGreaterThanOrEqualTo(0);
        enforcementStepIndex.Should().BeGreaterThan(testStepIndex);
    }

    [Fact]
    public void Release_IsSemVerTagOnlyWithMinimalPublishPermissionsAndVersionedImages()
    {
        var workflow = ReadRepositoryFile(".github/workflows/release.yml");

        workflow.Should().Contain("tags:\n      - \"v*.*.*\"");
        workflow.Should().NotContain("pull_request:");
        workflow.Should().Contain("re.fullmatch(pattern, tag)");
        workflow.Should().Contain("version=\"${GITHUB_REF_NAME#v}\"");
        workflow.Should().Contain("dockerVersion");
        workflow.Should().Contain("src/backend/Dockerfile");
        workflow.Should().Contain("src/frontend/Dockerfile");
        workflow.Should().Contain("docker push \"${imageName}:${imageVersion}\"");
        workflow.Should().Contain("docker push \"${imageName}:${imageVersion}-${commitSha}\"");
        workflow.Should().Contain("contents: read");
        workflow.Should().Contain("packages: write");
        Regex.IsMatch(workflow, "deploy", RegexOptions.IgnoreCase).Should().BeFalse();
        Regex.IsMatch(workflow, "migration", RegexOptions.IgnoreCase).Should().BeFalse();
        Regex.IsMatch(workflow, "kubectl", RegexOptions.IgnoreCase).Should().BeFalse();
        Regex.IsMatch(workflow, "azure", RegexOptions.IgnoreCase).Should().BeFalse();
        Regex.IsMatch(workflow, "aws", RegexOptions.IgnoreCase).Should().BeFalse();
        Regex.IsMatch(workflow, "gcp", RegexOptions.IgnoreCase).Should().BeFalse();
    }

    [Fact]
    public void Actions_UseImmutableCommitReferences()
    {
        var workflowFiles = Directory.EnumerateFiles(
            Path.Combine(RepositoryRoot, ".github"), "*.yml", SearchOption.AllDirectories);
        var usesLines = workflowFiles
            .SelectMany(file => File.ReadLines(file))
            .Where(line => line.TrimStart().StartsWith("uses:", StringComparison.Ordinal))
            .ToArray();

        usesLines.Should().NotBeEmpty();
        usesLines.Should().OnlyContain(line =>
            Regex.IsMatch(line, @"uses:\s+[^\s@]+@[0-9a-f]{40}\s*$"));
    }

    [Fact]
    public void Release_ReferencesOnlyTheGitHubRuntimeTokenAndNoCloudSecrets()
    {
        var release = ReadRepositoryFile(".github/workflows/release.yml");
        var ci = ReadRepositoryFile(".github/workflows/ci.yml");
        var codeql = ReadRepositoryFile(".github/workflows/codeql.yml");
        var exampleEnvironment = ReadRepositoryFile(".env.example");

        Regex.Matches(release, @"\$\{\{\s*secrets\.([A-Za-z0-9_]+)")
            .Select(match => match.Groups[1].Value)
            .Should().OnlyContain(secret => secret == "GITHUB_TOKEN");
        ci.Should().NotContain("secrets.");
        codeql.Should().NotContain("secrets.");
        exampleEnvironment.Should().NotContain("GRAFANA_CLOUD_API_KEY");
        exampleEnvironment.Should().NotContain("AWS_ACCESS_KEY_ID");
        exampleEnvironment.Should().NotContain("AZURE_CLIENT_SECRET");
    }

    private static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, ".github")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException("Repository root was not found from the test base directory.");
        }
    }

    private static string ReadRepositoryFile(string relativePath)
        => File.ReadAllText(Path.Combine(RepositoryRoot, relativePath));
}
