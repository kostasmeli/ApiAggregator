using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using ApiAggregator.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Sources;

public class SpotifySource : IExternalSource
{
    public const string AuthClientName = "SpotifyAuth";
    private const string TokenCacheKey = "spotify-token";

    private readonly HttpClient _http;
    private readonly IHttpClientFactory _factory;
    private readonly IMemoryCache _cache;
    private readonly SpotifyOptions _options;

    public SpotifySource(
        HttpClient http, IHttpClientFactory factory, IMemoryCache cache, IOptions<SpotifyOptions> options)
    {
        _options = options.Value;
        _http = http;
        _factory = factory;
        _cache = cache;
        _http.BaseAddress = new Uri(_options.BaseUrl);
    }

    public string Name => "Spotify";
    public string Category => "music";
    public TimeSpan CacheDuration => TimeSpan.FromMinutes(_options.CacheMinutes);

    public string? SelectInput(AggregateQuery query) => query.Query;

    public async Task<IReadOnlyList<AggregatedItem>> FetchAsync(string input, CancellationToken ct)
    {
        var token = await GetTokenAsync(ct);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"v1/search?q={Uri.EscapeDataString(input)}&type=track&limit={_options.MaxItems}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _http.SendAsync(request, ct);
        // A revoked token would otherwise stay cached until it expires; drop it so the next call fetches a new one.
        if (response.StatusCode == HttpStatusCode.Unauthorized) _cache.Remove(TokenCacheKey);
        response.EnsureSuccessStatusCode();
        var search = await response.Content.ReadFromJsonAsync<SearchResponse>(ct)
                     ?? throw new InvalidOperationException("Empty Spotify response");

        return search.Tracks.Items
            .Select(t => new AggregatedItem(Name, Category, t.Name,
                $"{string.Join(", ", t.Artists.Select(a => a.Name))} — {t.Album.Name}",
                ParseReleaseDate(t.Album.ReleaseDate), t.ExternalUrls.Spotify))
            .ToList();
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (_cache.TryGetValue(TokenCacheKey, out string? cached) && cached is not null)
            return cached;

        // Separate client without TimingHandler: the token call is not counted in statistics.
        var auth = _factory.CreateClient(AuthClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, _options.TokenUrl)
        {
            Content = new FormUrlEncodedContent([new("grant_type", "client_credentials")])
        };
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await auth.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ct)
                    ?? throw new InvalidOperationException("Empty Spotify token response");

        // Expire a minute early so we never send a token that is about to run out.
        _cache.Set(TokenCacheKey, token.AccessToken, TimeSpan.FromSeconds(token.ExpiresIn - 60));
        return token.AccessToken;
    }

    // Spotify gives "1998", "1998-05" or "1998-05-12" depending on the album.
    private static DateTimeOffset? ParseReleaseDate(string? value) =>
        DateTimeOffset.TryParseExact(value, ["yyyy-MM-dd", "yyyy-MM", "yyyy"], CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal, out var date) ? date : null;

    private record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);

    private record SearchResponse(Tracks Tracks);

    private record Tracks(List<Track> Items);

    private record Track(
        string Name,
        List<Artist> Artists,
        Album Album,
        [property: JsonPropertyName("external_urls")] ExternalUrls ExternalUrls);

    private record Artist(string Name);

    private record Album(string Name, [property: JsonPropertyName("release_date")] string? ReleaseDate);

    private record ExternalUrls(string? Spotify);
}
