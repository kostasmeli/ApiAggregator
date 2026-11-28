using ApiAggregator.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Statistics;

public class StatisticsStore(IOptions<StatisticsOptions> options)
{
    // Count and total milliseconds are enough to compute any average later.
    private class Counter
    {
        public int Count;
        public double TotalMs;

        public void Add(double ms)
        {
            Count++;
            TotalMs += ms;
        }

        public Bucket ToBucket() => new(Count, Count == 0 ? 0 : (long)Math.Round(TotalMs / Count));
    }

    private class ApiCounters
    {
        public int Failed;
        public readonly Counter All = new();
        public readonly Counter Fast = new();
        public readonly Counter Average = new();
        public readonly Counter Slow = new();
    }

    private readonly Lock _lock = new();
    private readonly Dictionary<string, ApiCounters> _apis = [];

    public void Record(string api, double elapsedMs, bool failed)
    {
        lock (_lock)
        {
            if (!_apis.TryGetValue(api, out var c))
                _apis[api] = c = new ApiCounters();

            c.All.Add(elapsedMs);
            if (failed) c.Failed++;

            var bucket = elapsedMs < options.Value.FastMs ? c.Fast
                : elapsedMs <= options.Value.SlowMs ? c.Average
                : c.Slow;
            bucket.Add(elapsedMs);
        }
    }

    public IReadOnlyList<ApiStatistics> Snapshot(IEnumerable<string> apiNames)
    {
        lock (_lock)
        {
            return apiNames.Select(name =>
            {
                var c = _apis.GetValueOrDefault(name) ?? new ApiCounters();
                return new ApiStatistics(name, c.All.Count, c.Failed, c.All.ToBucket().AverageMs,
                    new Buckets(c.Fast.ToBucket(), c.Average.ToBucket(), c.Slow.ToBucket()));
            }).ToList();
        }
    }
}
