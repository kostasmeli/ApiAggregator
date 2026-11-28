using System.Net;
using ApiAggregator.Models;
using ApiAggregator.Sources;
using ApiAggregator.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Tests;

public class WeatherSourceTests
{
    private const string Json = """
        {"weather":[{"description":"light rain"}],"main":{"temp":18.4,"feels_like":17.6,"humidity":72},
         "wind":{"speed":3.5},"dt":1700000000,"id":264371,"name":"Athens"}
        """;

    private static (WeatherSource Source, List<Uri> Requests) Create(string units = "metric")
    {
        var requests = new List<Uri>();
        var handler = new FakeHttpMessageHandler(responder: r =>
        {
            requests.Add(r.RequestUri!);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json) };
        });
        var options = Options.Create(new WeatherOptions { BaseUrl = "https://owm.test/", ApiKey = "k e", Units = units });
        return (new WeatherSource(new HttpClient(handler), options), requests);
    }

    [Fact]
    public async Task Maps_Response_ToOneItem()
    {
        var (source, requests) = Create();

        var item = Assert.Single(await source.FetchAsync("New York", CancellationToken.None));

        Assert.Equal("Athens: 18°C, light rain", item.Title);
        Assert.Equal("Feels like 18°C, humidity 72%, wind 3.5 m/s", item.Description);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), item.Date);
        Assert.Equal("https://openweathermap.org/city/264371", item.Url);
        Assert.Equal("weather", item.Category);
        var url = requests.Single().AbsoluteUri;
        Assert.StartsWith("https://owm.test/data/2.5/weather?", url);
        Assert.Contains("q=New%20York", url);
        Assert.Contains("units=metric", url);
        Assert.Contains("appid=k%20e", url);
    }

    [Fact]
    public async Task Imperial_UsesFahrenheitAndMph()
    {
        var (source, _) = Create("imperial");

        var item = Assert.Single(await source.FetchAsync("Athens", CancellationToken.None));

        Assert.Equal("Athens: 18°F, light rain", item.Title);
        Assert.EndsWith("mph", item.Description);
    }
}
