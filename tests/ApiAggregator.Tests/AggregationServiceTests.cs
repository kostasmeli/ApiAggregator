using System.Globalization;
using ApiAggregator.Models;
using ApiAggregator.Services;
using ApiAggregator.Tests.Fakes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Tests;

public class AggregationServiceTests
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    private AggregationService Create(params FakeSource[] sources) =>
        new(sources, _cache, Options.Create(new AggregationOptions()), NullLogger<AggregationService>.Instance);

    private static AggregatedItem Item(string source, string category, string title, string? date) =>
        new(source, category, title, null, date is null ? null : DateTimeOffset.Parse(date, CultureInfo.InvariantCulture), null);

    private static AggregateQuery Athens => new() { City = "Athens" };

    [Fact]
    public async Task OneSourceFails_OthersStillOk()
    {
        var weather = new FakeSource("Weather", "weather", Item("Weather", "weather", "w", "2024-01-01")) { ShouldThrow = true };
        var news = new FakeSource("News", "news", Item("News", "news", "n", "2024-01-02"));

        var response = await Create(weather, news).AggregateAsync(Athens, CancellationToken.None);

        Assert.Equal(SourceStatus.Unavailable, response.Sources[0].Status);
        Assert.Equal("Source unavailable", response.Sources[0].Error);
        Assert.Equal(SourceStatus.Ok, response.Sources[1].Status);
        Assert.Equal(1, response.TotalItems);
    }

    [Fact]
    public async Task SecondCall_IsCached_AndSourceNotCalledAgain()
    {
        var news = new FakeSource("News", "news", Item("News", "news", "n", "2024-01-02"));
        var service = Create(news);

        await service.AggregateAsync(Athens, CancellationToken.None);
        // Different case and spaces must hit the same cache entry.
        var second = await service.AggregateAsync(new AggregateQuery { City = "  ATHENS " }, CancellationToken.None);

        Assert.Equal(SourceStatus.Cached, second.Sources[0].Status);
        Assert.Equal(1, news.CallCount);
        Assert.Equal(1, second.TotalItems);
    }

    [Fact]
    public async Task FailureAfterCacheExpiry_ReturnsStaleItems()
    {
        var news = new FakeSource("News", "news", Item("News", "news", "n", "2024-01-02"));
        var service = Create(news);
        await service.AggregateAsync(Athens, CancellationToken.None);

        _cache.Remove("News:athens"); // simulates the normal cache entry expiring; key format from AggregationService
        news.ShouldThrow = true;
        var response = await service.AggregateAsync(Athens, CancellationToken.None);

        Assert.Equal(SourceStatus.Stale, response.Sources[0].Status);
        Assert.Equal("Source unavailable", response.Sources[0].Error);
        Assert.Equal("n", Assert.Single(response.Items).Title);
    }

    [Fact]
    public async Task MissingInput_IsSkipped_AndSourceNotCalled()
    {
        var news = new FakeSource("News", "news");

        var response = await Create(news).AggregateAsync(new AggregateQuery(), default);

        Assert.Equal(SourceStatus.Skipped, response.Sources[0].Status);
        Assert.Null(response.Sources[0].Error);
        Assert.Equal(0, news.CallCount);
    }

    [Fact]
    public async Task Category_OnlyCallsMatchingSources_OthersAreNotListed()
    {
        var weather = new FakeSource("Weather", "weather", Item("Weather", "weather", "w", "2024-01-01"));
        var news = new FakeSource("News", "news", Item("News", "news", "n", "2024-01-02"));

        var response = await Create(weather, news).AggregateAsync(new AggregateQuery { City = "athens", Category = "NEWS" }, default);

        Assert.Equal(0, weather.CallCount);
        Assert.Equal(1, news.CallCount);
        Assert.Equal("News", Assert.Single(response.Sources).Name);
    }

    [Fact]
    public async Task DateFilter_IsInclusive_AndExcludesItemsWithoutDate()
    {
        var news = new FakeSource("News", "news",
            Item("News", "news", "before", "2024-01-01T00:00:00Z"),
            Item("News", "news", "from", "2024-02-01T00:00:00Z"),
            Item("News", "news", "to", "2024-03-01T00:00:00Z"),
            Item("News", "news", "after", "2024-04-01T00:00:00Z"),
            Item("News", "news", "undated", null));
        var query = new AggregateQuery
        {
            City = "athens",
            From = DateTimeOffset.Parse("2024-02-01T00:00:00Z", CultureInfo.InvariantCulture),
            To = DateTimeOffset.Parse("2024-03-01T00:00:00Z", CultureInfo.InvariantCulture)
        };

        var response = await Create(news).AggregateAsync(query, CancellationToken.None);

        Assert.Equal(["to", "from"], response.Items.Select(i => i.Title));
    }

    [Fact]
    public async Task DefaultSort_IsDateDescending_WithUndatedLast()
    {
        var news = new FakeSource("News", "news",
            Item("News", "news", "undated", null),
            Item("News", "news", "old", "2024-01-01"),
            Item("News", "news", "new", "2024-03-01"));

        var response = await Create(news).AggregateAsync(Athens, CancellationToken.None);

        Assert.Equal(["new", "old", "undated"], response.Items.Select(i => i.Title));
    }

    [Fact]
    public async Task DateAscending_StillPutsUndatedLast()
    {
        var news = new FakeSource("News", "news",
            Item("News", "news", "undated", null),
            Item("News", "news", "old", "2024-01-01"),
            Item("News", "news", "new", "2024-03-01"));

        var response = await Create(news).AggregateAsync(new AggregateQuery { City = "athens", Order = "asc" }, CancellationToken.None);

        Assert.Equal(["old", "new", "undated"], response.Items.Select(i => i.Title));
    }

    [Fact]
    public async Task SortByTitle_Ascending_IgnoresCase()
    {
        var news = new FakeSource("News", "news",
            Item("News", "news", "banana", "2024-01-01"),
            Item("News", "news", "Cherry", "2024-01-02"),
            Item("News", "news", "apple", null));

        var response = await Create(news).AggregateAsync(new AggregateQuery { City = "athens", SortBy = "title", Order = "asc" }, CancellationToken.None);

        Assert.Equal(["apple", "banana", "Cherry"], response.Items.Select(i => i.Title));
    }
}
