using ApiAggregator.Models;

namespace ApiAggregator.Sources;

public interface IExternalSource
{
    string Name { get; }              // "Weather", "News" or "Spotify"
    string Category { get; }          // "weather", "news" or "music"
    TimeSpan CacheDuration { get; }

    // The input this source needs (city or query). Null or blank means the source is skipped.
    string? SelectInput(AggregateQuery query);

    Task<IReadOnlyList<AggregatedItem>> FetchAsync(string input, CancellationToken ct);
}
