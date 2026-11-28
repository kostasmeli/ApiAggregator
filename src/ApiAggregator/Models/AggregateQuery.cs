using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Models;

public class AggregateQuery : IValidatableObject
{
    public string? City { get; set; }
    public string? Query { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? Order { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (string.IsNullOrWhiteSpace(City) && string.IsNullOrWhiteSpace(Query))
            yield return new("Either city or query is required.", [nameof(City), nameof(Query)]);

        if (!IsAllowed(Category, "weather", "news", "music"))
            yield return new("Category must be weather, news or music.", [nameof(Category)]);

        if (!IsAllowed(SortBy, "date", "title"))
            yield return new("SortBy must be date or title.", [nameof(SortBy)]);

        if (!IsAllowed(Order, "asc", "desc"))
            yield return new("Order must be asc or desc.", [nameof(Order)]);

        if (From > To) // false when either is null
            yield return new("From must not be after to.", [nameof(From), nameof(To)]);
    }

    // Optional values: null passes, anything else must match, ignoring case.
    private static bool IsAllowed(string? value, params string[] allowed) =>
        value is null || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
