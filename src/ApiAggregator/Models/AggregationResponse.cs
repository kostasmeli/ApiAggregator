namespace ApiAggregator.Models;

public record AggregationResponse(
    int TotalItems, IReadOnlyList<AggregatedItem> Items, IReadOnlyList<SourceResult> Sources);
