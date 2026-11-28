namespace ApiAggregator.Models;

// Validation is added together with the /api/aggregate controller.
public class AggregateQuery
{
    public string? City { get; set; }
    public string? Query { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? Order { get; set; }
}
