using ApiAggregator.Models;
using ApiAggregator.Sources;

namespace ApiAggregator.Tests.Fakes;

public class FakeSource(string name, string category, params AggregatedItem[] items) : IExternalSource
{
    public string Name { get; } = name;
    public string Category { get; } = category;
    public TimeSpan CacheDuration { get; } = TimeSpan.FromMinutes(5);

    public bool ShouldThrow { get; set; }
    public int CallCount { get; private set; }

    // Fakes read the city, like the weather source will.
    public string? SelectInput(AggregateQuery query) => query.City;

    public Task<IReadOnlyList<AggregatedItem>> FetchAsync(string input, CancellationToken ct)
    {
        CallCount++;
        if (ShouldThrow) throw new HttpRequestException("boom");
        return Task.FromResult<IReadOnlyList<AggregatedItem>>(items);
    }
}
