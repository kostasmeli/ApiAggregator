using ApiAggregator.Models;
using ApiAggregator.Statistics;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Tests;

public class StatisticsStoreTests
{
    private readonly StatisticsStore _store = new(Options.Create(new StatisticsOptions()));

    [Fact]
    public void ParallelRecords_GiveExactTotals()
    {
        Parallel.For(0, 10_000, i => _store.Record("News", 100, failed: i % 10 == 0));

        var stats = _store.Snapshot(["News"])[0];

        Assert.Equal(10_000, stats.TotalRequests);
        Assert.Equal(1_000, stats.FailedRequests);
        Assert.Equal(10_000, stats.Buckets.Fast.Count);
        Assert.Equal(100, stats.AverageMs);
    }

    [Theory]
    [InlineData(199, "fast")]
    [InlineData(200, "average")]
    [InlineData(500, "average")]
    [InlineData(501, "slow")]
    public void BucketBoundaries(double ms, string expected)
    {
        _store.Record("News", ms, failed: false);

        var b = _store.Snapshot(["News"])[0].Buckets;

        var counts = new Dictionary<string, int> { ["fast"] = b.Fast.Count, ["average"] = b.Average.Count, ["slow"] = b.Slow.Count };
        Assert.Equal(1, counts[expected]);
        Assert.Equal(1, counts.Values.Sum());
    }

    [Fact]
    public void AverageIsRoundedToWholeMs()
    {
        _store.Record("News", 100, false);
        _store.Record("News", 101.4, false);

        Assert.Equal(101, _store.Snapshot(["News"])[0].AverageMs); // 100.7 rounds to 101
    }

    [Fact]
    public void Snapshot_IncludesUncalledApi_WithZeros()
    {
        _store.Record("News", 100, false);

        var stats = _store.Snapshot(["News", "Spotify"]);

        Assert.Equal(2, stats.Count);
        var spotify = stats[1];
        Assert.Equal("Spotify", spotify.Api);
        Assert.Equal(0, spotify.TotalRequests);
        Assert.Equal(0, spotify.AverageMs);
        Assert.Equal(0, spotify.Buckets.Slow.AverageMs);
    }
}
