using System.Net.Http.Json;
using System.Text.Json.Serialization;
using ApiAggregator.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources;

public class WeatherSource : IExternalSource
{
    private readonly HttpClient _http;
    private readonly WeatherOptions _options;

    public WeatherSource(HttpClient http, IOptions<WeatherOptions> options)
    {
        _options = options.Value;
        _http = http;
        _http.BaseAddress = new Uri(_options.BaseUrl);
    }

    public string Name => "Weather";
    public string Category => "weather";
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(_options.CacheMinutes);

    public string? SelectInput(AggregateQuery query) => query.City;

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(string input, CancellationToken ct)
    {
        var url = $"data/2.5/weather?q={Uri.EscapeDataString(input)}&units={Uri.EscapeDataString(_options.Units)}" +
                  $"&appid={Uri.EscapeDataString(_options.ApiKey)}";
        var w = await _http.GetFromJsonAsync<WeatherResponse>(url, ct)
                ?? throw new InvalidOperationException("Empty weather response");

        var imperial = _options.Units == "imperial";
        var unit = _options.Units switch { "metric" => "°C", "imperial" => "°F", _ => "K" };
        var title = $"{w.Name}: {Math.Round(w.Main.Temp)}{unit}, {w.Weather[0].Description}";
        var description = $"Feels like {Math.Round(w.Main.FeelsLike)}{unit}, humidity {w.Main.Humidity}%, " +
                          $"wind {w.Wind.Speed} {(imperial ? "mph" : "m/s")}";

        return [new AggregatedItem(Name, Category, title, description,
            DateTimeOffset.FromUnixTimeSeconds(w.Dt), $"https://openweathermap.org/city/{w.Id}")];
    }

    private record WeatherResponse(
        int Id, string Name, long Dt, WeatherMain Main, WeatherWind Wind, List<WeatherDescription> Weather);

    private record WeatherMain(
        double Temp, [property: JsonPropertyName("feels_like")] double FeelsLike, int Humidity);

    private record WeatherWind(double Speed);

    private record WeatherDescription(string Description);
}
