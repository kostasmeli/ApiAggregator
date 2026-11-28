namespace ApiAggregator.Models;

public class WeatherOptions
{
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string Units { get; set; } = "metric";
    public int CacheMinutes { get; set; } = 5;
}
