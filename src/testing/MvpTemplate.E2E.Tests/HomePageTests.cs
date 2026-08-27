using Microsoft.Playwright.Xunit;

namespace MvpTemplate.E2E.Tests;

public sealed class HomePageTests : PageTest
{
    private static string FrontendUrl =>
        Environment.GetEnvironmentVariable("E2E_BASE_URL")?.TrimEnd('/')
        is { Length: > 0 } configuredUrl
            ? configuredUrl
            : "http://localhost:3000";

    [Fact]
    [Trait("Category", "E2E")]
    public async Task HomePage_DisplaysMessageFromBackend()
    {
        await Page.GotoAsync(FrontendUrl);

        await Expect(Page.GetByTestId("backend-message"))
            .ToHaveTextAsync("Hello from Backend");
    }
}
