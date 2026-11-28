using System.Net;
using System.Net.Http.Json;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ApiAggregator.Tests;

public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private record Resp(string AccessToken, DateTimeOffset ExpiresAt);
    private record Stat(string Api, int TotalRequests);

    private Task<HttpResponseMessage> Post(string user, string pass) =>
        factory.CreateClient().PostAsJsonAsync("/auth/token", new { username = user, password = pass });

    [Fact]
    public async Task ValidCredentials_ReturnsJwt()
    {
        var r = await Post("demo", "demo-password");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var body = await r.Content.ReadFromJsonAsync<Resp>();
        Assert.False(string.IsNullOrEmpty(body!.AccessToken));
        var jwt = new JsonWebToken(body.AccessToken);
        Assert.Equal("ApiAggregator", jwt.Issuer);
        Assert.Contains("ApiAggregator", jwt.Audiences);
    }

    [Fact]
    public async Task WrongPassword_Returns401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("demo", "nope")).StatusCode);

    [Fact]
    public async Task EmptyFields_Returns400() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("", "")).StatusCode);

    [Fact]
    public async Task NoToken_Returns401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/statistics")).StatusCode);

    [Fact]
    public async Task ValidToken_Returns200()
    {
        var token = (await (await Post("demo", "demo-password")).Content.ReadFromJsonAsync<Resp>())!.AccessToken;
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var response = await client.GetAsync("/api/statistics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stats = await response.Content.ReadFromJsonAsync<List<Stat>>();
        Assert.Equal(["Weather", "News", "Spotify"], stats!.Select(s => s.Api));
        Assert.All(stats!, s => Assert.Equal(0, s.TotalRequests));
    }
}
