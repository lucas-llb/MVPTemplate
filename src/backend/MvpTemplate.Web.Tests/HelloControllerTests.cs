using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MvpTemplate.Web.Controllers;
using MvpTemplate.Infrastructure.Caching;

namespace MvpTemplate.Web.Tests;

public class HelloControllerTests
{
    [Fact]
    public async Task Get_ReturnsOkWithExpectedMessage()
    {
        var controller = new HelloController(
            NullLogger<HelloController>.Instance,
            new DisabledCacheService());

        var result = await controller.Get(CancellationToken.None);

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var value = okResult.Value;
        value.Should().BeEquivalentTo(new { message = "Hello from Backend" });
    }
}
