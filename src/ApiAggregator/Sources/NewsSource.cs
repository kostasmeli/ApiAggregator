using System.Net.Http.Json;
using ApiAggregator.Models;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources;

public class NewsSource : IExternalSource
{
    private readonly HttpClient _http;
    private readonly NewsOptions _options;

    public NewsSource(HttpClient http, IOptions<NewsOptions> options)
    {
        _options = options.Value;
        _http = http;
        _http.BaseAddress = new Uri(_options.BaseUrl);
        _http.DefaultRequestHeaders.Add("X-Api-Key", _options.ApiKey);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("ApiAggregator/1.0"); // NewsAPI rejects requests without one
    }

    public string Name => "News";
    public string Category => "news";
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(_options.CacheMinutes);

    public string? SelectInput(AggregateQuery query) => query.Query;

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(string input, CancellationToken ct)
    {
        var url = $"v2/everything?q={Uri.EscapeDataString(input)}&language={Uri.EscapeDataString(_options.Language)}" +
                  $"&pageSize={_options.MaxItems}&sortBy=publishedAt";
        var response = await _http.GetFromJsonAsync<NewsResponse>(url, ct)
                       ?? throw new InvalidOperationException("Empty news response");

        return response.Articles
            .Select(a => new AggregatedItem(Name, Category, a.Title, a.Description, a.PublishedAt, a.Url))
            .ToList();
    }

    private record NewsResponse(List<Article> Articles);

    private record Article(string Title, string? Description, DateTimeOffset? PublishedAt, string? Url);
}
