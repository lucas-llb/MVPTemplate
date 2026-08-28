using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using MvpTemplate.Web.Tests.Infrastructure;

namespace MvpTemplate.Web.Tests;

 [Collection(PostgreSqlRedisCollection.Name)]
public sealed class HelloIntegrationTests : IDisposable
{
    private readonly MvpTemplateWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public HelloIntegrationTests(PostgreSqlRedisFixture fixture)
    {
        _factory = new MvpTemplateWebApplicationFactory(fixture);
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Get_Hello_ReturnsOkWithMessage()
    {
        var response = await _client.GetAsync("/api/hello");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<HelloResponse>();
        body.Should().NotBeNull();
        body!.Message.Should().Be("Hello from Backend");
    }

    public void Dispose() => _factory.Dispose();

    private record HelloResponse(string Message);
}
