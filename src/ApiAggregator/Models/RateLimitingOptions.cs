namespace ApiAggregator.Models;

public class RateLimitingOptions
{
    public int PermitLimit { get; set; } = 10;
    public int WindowSeconds { get; set; } = 60;
}
