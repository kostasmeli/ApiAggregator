namespace ApiAggregator.Models;

public class NewsOptions
{
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string Language { get; set; } = "en";
    public int MaxItems { get; set; } = 10;
    public int CacheMinutes { get; set; } = 5;
}
