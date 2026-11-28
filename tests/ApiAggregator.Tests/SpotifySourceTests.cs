using System.Net;
using ApiAggregator.Models;
using ApiAggregator.Sources;
using ApiAggregator.Tests.Fakes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Tests;

public class SpotifySourceTests
{
    private int _tokenCalls;

    private static string SearchJson(string releaseDate) => $$$"""
        {"tracks":{"items":[{"name":"Song","artists":[{"name":"A"},{"name":"B"}],
          "album":{"name":"Album","release_date":"{{{releaseDate}}}"},
          "external_urls":{"spotify":"https://open.spotify.com/track/1"}}]}}
        """;

    private SpotifySource Create(string releaseDate = "1998-05-12")
    {
        var tokenHandler = new FakeHttpMessageHandler(responder: r =>
        {
            Assert.Equal(HttpMethod.Post, r.Method);
            Assert.Equal("https://auth.test/token", r.RequestUri!.AbsoluteUri);
            Assert.Equal("Basic aWQ6cw==", r.Headers.Authorization!.ToString()); // base64("id:s")
            _tokenCalls++;
            return new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent("""{"access_token":"tok","expires_in":3600}""") };
        });
        var searchHandler = new FakeHttpMessageHandler(responder: r =>
        {
            Assert.Equal("Bearer tok", r.Headers.Authorization!.ToString());
            Assert.StartsWith("/v1/search?q=", r.RequestUri!.PathAndQuery);
            Assert.EndsWith("&type=track&limit=10", r.RequestUri.PathAndQuery);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(SearchJson(releaseDate)) };
        });
        var options = Options.Create(new SpotifyOptions
            { BaseUrl = "https://sp.test/", TokenUrl = "https://auth.test/token", ClientId = "id", ClientSecret = "s" });
        return new SpotifySource(new HttpClient(searchHandler), new FakeHttpClientFactory(tokenHandler),
            new MemoryCache(new MemoryCacheOptions()), options);
    }

    [Fact]
    public async Task Maps_Tracks()
    {
        var item = Assert.Single(await Create().FetchAsync("song", CancellationToken.None));

        Assert.Equal("Song", item.Title);
        Assert.Equal("A, B — Album", item.Description);
        Assert.Equal(new DateTimeOffset(1998, 5, 12, 0, 0, 0, TimeSpan.Zero), item.Date);
        Assert.Equal("https://open.spotify.com/track/1", item.Url);
        Assert.Equal("music", item.Category);
    }

    [Theory]
    [InlineData("1998", 1998, 1, 1)]
    [InlineData("1998-05", 1998, 5, 1)]
    [InlineData("1998-05-12", 1998, 5, 12)]
    public async Task ReleaseDate_IsParsed(string value, int year, int month, int day)
    {
        var item = Assert.Single(await Create(value).FetchAsync("song", CancellationToken.None));

        Assert.Equal(new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero), item.Date);
    }

    [Fact]
    public async Task UnparseableReleaseDate_IsNull()
    {
        var item = Assert.Single(await Create("garbage").FetchAsync("song", CancellationToken.None));

        Assert.Null(item.Date);
    }

    [Fact]
    public async Task Token_IsCachedBetweenFetches()
    {
        var source = Create();

        await source.FetchAsync("a", CancellationToken.None);
        await source.FetchAsync("b", CancellationToken.None);

        Assert.Equal(1, _tokenCalls);
    }
}
