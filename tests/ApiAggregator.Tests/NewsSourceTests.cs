using System.Net;
using ApiAggregator.Models;
using ApiAggregator.Sources;
using ApiAggregator.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Tests;

public class NewsSourceTests
{
    private const string Json = """
        {"articles":[
          {"title":"First","description":"d1","publishedAt":"2024-05-01T10:00:00Z","url":"https://n.test/1"},
          {"title":"Second","description":null,"publishedAt":"2024-05-02T10:00:00Z","url":"https://n.test/2"}]}
        """;

    [Fact]
    public async Task Maps_Articles_AndSendsKeyAndParams()
    {
        HttpRequestMessage? sent = null;
        var handler = new FakeHttpMessageHandler(responder: r =>
        {
            sent = r;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json) };
        });
        var options = Options.Create(new NewsOptions
            { BaseUrl = "https://news.test/", ApiKey = "secret", Language = "de", MaxItems = 7 });
        var source = new NewsSource(new HttpClient(handler), options);

        var items = await source.FetchAsync("climate change", CancellationToken.None);

        Assert.Equal(2, items.Count);
        Assert.Equal(new AggregatedItem("News", "news", "First", "d1",
            DateTimeOffset.Parse("2024-05-01T10:00:00Z"), "https://n.test/1"), items[0]);
        Assert.Null(items[1].Description);
        Assert.Equal("secret", sent!.Headers.GetValues("X-Api-Key").Single());
        Assert.NotEmpty(sent.Headers.UserAgent);
        var url = sent.RequestUri!.AbsoluteUri;
        Assert.StartsWith("https://news.test/v2/everything?", url);
        Assert.Contains("q=climate%20change", url);
        Assert.Contains("language=de", url);
        Assert.Contains("pageSize=7", url);
    }
}
