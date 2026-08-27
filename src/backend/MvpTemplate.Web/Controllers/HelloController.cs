using Microsoft.AspNetCore.Mvc;

namespace MvpTemplate.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HelloController : ControllerBase
{
    private readonly ILogger<HelloController> _logger;

    public HelloController(ILogger<HelloController> logger)
    {
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Get()
    {
        _logger.LogInformation("HelloController.Get called");
        return Ok(new { message = "Hello from Backend" });
    }
}
