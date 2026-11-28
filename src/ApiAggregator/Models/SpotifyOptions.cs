namespace ApiAggregator.Models;

public class SpotifyOptions
{
    public string BaseUrl { get; set; } = "";
    public string TokenUrl { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public int MaxItems { get; set; } = 10;
    public int CacheMinutes { get; set; } = 5;
}
