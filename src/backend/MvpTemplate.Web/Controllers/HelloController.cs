using Microsoft.AspNetCore.Mvc;
using MvpTemplate.Domain.Interfaces;

namespace MvpTemplate.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HelloController : ControllerBase
{
    private readonly ILogger<HelloController> _logger;
    private readonly ICacheService _cache;

    public HelloController(ILogger<HelloController> logger, ICacheService cache)
    {
        _logger = logger;
        _cache = cache;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        _logger.LogInformation("HelloController.Get called");
        const string key = "hello-message:v1";
        const string message = "Hello from Backend";
        var cached = await _cache.GetAsync<string>(key, cancellationToken);
        if (cached is not null)
        {
            return Ok(new { message = cached });
        }

        await _cache.SetAsync(key, message, TimeSpan.FromSeconds(30), cancellationToken);
        return Ok(new { message });
    }
}
