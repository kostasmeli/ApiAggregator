namespace ApiAggregator.Models;

public record AggregatedItem(
    string Source, string Category, string Title, string? Description, DateTimeOffset? Date, string? Url);
