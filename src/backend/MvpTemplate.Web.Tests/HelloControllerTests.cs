using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MvpTemplate.Web.Controllers;

namespace MvpTemplate.Web.Tests;

public class HelloControllerTests
{
    [Fact]
    public void Get_ReturnsOkWithExpectedMessage()
    {
        var controller = new HelloController(NullLogger<HelloController>.Instance);

        var result = controller.Get();

        var okResult = result.Should().BeOfType<OkObjectResult>().Subject;
        var value = okResult.Value;
        value.Should().BeEquivalentTo(new { message = "Hello from Backend" });
    }
}
