using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiAggregator.Models;
using ApiAggregator.Sources;
using ApiAggregator.Tests.Fakes;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ApiAggregator.Tests;

public class AggregateEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private record Token(string AccessToken);

    private readonly FakeSource _fake = new("Fake", "weather",
        new AggregatedItem("Fake", "weather", "Athens: 18C", null, DateTimeOffset.UtcNow, null));

    // Logged-in client whose three real sources are replaced by the fake, so no test makes real HTTP calls.
    private async Task<HttpClient> LoginAsync()
    {
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IExternalSource>();
            s.AddSingleton<IExternalSource>(_fake);
        })).CreateClient();
        var response = await client.PostAsJsonAsync("/auth/token", new { username = "demo", password = "demo-password" });
        var token = (await response.Content.ReadFromJsonAsync<Token>())!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    [Theory]
    [InlineData("")]
    [InlineData("?city=%20")]
    [InlineData("?city=athens&category=sports")]
    [InlineData("?city=athens&from=2025-01-02&to=2025-01-01")]
    [InlineData("?city=athens&from=abc")]
    [InlineData("?city=athens&sortBy=rating")]
    [InlineData("?city=athens&order=up")]
    public async Task InvalidQuery_Returns400ProblemDetails(string queryString)
    {
        var client = await LoginAsync();

        var response = await client.GetAsync("/api/aggregate" + queryString);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task ValidQuery_Returns200WithLowercaseStatus()
    {
        var client = await LoginAsync();

        var response = await client.GetAsync("/api/aggregate?city=athens&query=coldplay");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("totalItems").GetInt32());
        Assert.Equal("ok", body.GetProperty("sources")[0].GetProperty("status").GetString());
    }
}
