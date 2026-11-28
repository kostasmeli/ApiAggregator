using ApiAggregator.Models;
using ApiAggregator.Sources;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Services;

// Scoped, because the sources will be typed HttpClients, which must not be captured by a singleton.
public class AggregationService(
    IEnumerable<IExternalSource> sources,
    IMemoryCache cache,
    IOptions<AggregationOptions> options,
    ILogger<AggregationService> logger)
{
    public async Task<AggregationResponse> AggregateAsync(AggregateQuery query, CancellationToken ct)
    {
        var selected = sources
            .Where(s => query.Category is null || string.Equals(s.Category, query.Category, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var results = await Task.WhenAll(selected.Select(s => GetFromSourceAsync(s, query, ct)));

        var items = results.SelectMany(r => r.Items);
        if (query.From is not null || query.To is not null)
        {
            // Items without a date cannot be compared, so they are dropped when filtering by date.
            items = items.Where(i => i.Date is not null
                && (query.From is null || i.Date >= query.From)
                && (query.To is null || i.Date <= query.To));
        }

        var sorted = Sort(items, query).ToList();
        return new AggregationResponse(sorted.Count, sorted, results.Select(r => r.Result).ToList());
    }

    private async Task<(SourceResult Result, IReadOnlyList<AggregatedItem> Items)> GetFromSourceAsync(
        IExternalSource source, AggregateQuery query, CancellationToken ct)
    {
        var input = source.SelectInput(query)?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(input))
            return (new SourceResult(source.Name, SourceStatus.Skipped, 0, null), []);

        var key = $"{source.Name}:{input}";
        var staleKey = $"stale:{key}";

        if (cache.TryGetValue(key, out IReadOnlyList<AggregatedItem>? cached) && cached is not null)
            return (new SourceResult(source.Name, SourceStatus.Cached, cached.Count, null), cached);

        try
        {
            var items = await source.FetchAsync(input, ct);
            cache.Set(key, items, source.CacheDuration);
            cache.Set(staleKey, items, TimeSpan.FromHours(options.Value.StaleHours));
            return (new SourceResult(source.Name, SourceStatus.Ok, items.Count, null), items);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Source {Source} failed for input {Input}", source.Name, input);

            if (cache.TryGetValue(staleKey, out IReadOnlyList<AggregatedItem>? stale) && stale is not null)
                return (new SourceResult(source.Name, SourceStatus.Stale, stale.Count, "Source unavailable"), stale);

            return (new SourceResult(source.Name, SourceStatus.Unavailable, 0, "Source unavailable"), []);
        }
    }

    private static IEnumerable<AggregatedItem> Sort(IEnumerable<AggregatedItem> items, AggregateQuery query)
    {
        var byTitle = string.Equals(query.SortBy, "title", StringComparison.OrdinalIgnoreCase);
        // Default order: newest first for dates, A-Z for titles.
        var descending = query.Order is null
            ? !byTitle
            : string.Equals(query.Order, "desc", StringComparison.OrdinalIgnoreCase);

        if (byTitle)
            return descending
                ? items.OrderByDescending(i => i.Title, StringComparer.OrdinalIgnoreCase)
                : items.OrderBy(i => i.Title, StringComparer.OrdinalIgnoreCase);

        // Undated items go last in either direction (false sorts before true).
        var undatedLast = items.OrderBy(i => i.Date is null);
        return descending ? undatedLast.ThenByDescending(i => i.Date) : undatedLast.ThenBy(i => i.Date);
    }
}
