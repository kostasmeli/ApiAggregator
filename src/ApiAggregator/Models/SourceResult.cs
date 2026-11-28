namespace ApiAggregator.Models;

public record SourceResult(string Name, SourceStatus Status, int ItemCount, string? Error);
