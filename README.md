# API Aggregator

An ASP.NET Core (.NET 10) web API that calls three external APIs in parallel and returns one merged, filterable, sortable list. The sources are OpenWeatherMap (current weather for a city), NewsAPI (articles for a query) and Spotify (tracks for a query). Endpoints are protected with JWT, and the aggregate endpoint is rate limited per user. Results are cached in memory, failed sources fall back to stale data, and the API keeps request statistics per external API.

## Setup

### Prerequisites

- .NET 10 SDK

### Secrets

Values below are placeholders.

```bash
cd src/ApiAggregator
dotnet user-secrets set "Jwt:SigningKey" "replace-with-at-least-32-random-characters"
dotnet user-secrets set "UserCredentials:Username" "demo"
dotnet user-secrets set "UserCredentials:Password" "replace-me"
dotnet user-secrets set "Sources:Weather:ApiKey" "your-openweathermap-key"
dotnet user-secrets set "Sources:News:ApiKey" "your-newsapi-key"
dotnet user-secrets set "Sources:Spotify:ClientId" "your-spotify-client-id"
dotnet user-secrets set "Sources:Spotify:ClientSecret" "your-spotify-client-secret"
```

| Key | Purpose |
| --- | --- |
| `Jwt:SigningKey` | HMAC key for signing tokens, at least 32 characters |
| `UserCredentials:Username` / `Password` | The one login accepted by `POST /auth/token` |
| `Sources:Weather:ApiKey` | OpenWeatherMap key |
| `Sources:News:ApiKey` | NewsAPI key |
| `Sources:Spotify:ClientId` / `ClientSecret` | Spotify app credentials |

`Jwt` and `UserCredentials` are validated at startup. The app will not start without them.
A missing API key does not stop the app. That source's call fails and it is reported as `unavailable`.

Outside the Development environment user-secrets are not loaded. Use environment variables with `__` as the separator instead, for example `UserCredentials__Password` or `Sources__Weather__ApiKey`.

### Getting the API keys

- **OpenWeatherMap**: <https://home.openweathermap.org/api_keys> (new keys can take a while to activate)
- **NewsAPI**: <https://newsapi.org/register> (free plan: 100 requests/day)
- **Spotify**: <https://developer.spotify.com/dashboard>, create an app with Web API (the redirect URI is unused), then copy the Client ID and Secret

### Run and test

```bash
dotnet run --project src/ApiAggregator   # http profile, http://localhost:5175
dotnet test
```

The tests use fakes and in-memory config. They need no API keys or network.

### API docs and manual calls

- Scalar UI: <http://localhost:5175/scalar> (Development only). Call `POST /auth/token`, copy `accessToken`, and paste it into the Bearer auth box.
- `src/ApiAggregator/ApiAggregator.http` has ready-made requests for all endpoints.

## Endpoints

All endpoints except `POST /auth/token` need `Authorization: Bearer <token>`. A missing or invalid token gives 401. JSON is camelCase and the `status` values are written in lowercase.

### POST /auth/token

Body: `username` and `password`, both required. Returns 200 with a token, 400 if a field is missing, 401 if the credentials do not match.

```bash
curl -X POST http://localhost:5175/auth/token \
  -H "Content-Type: application/json" \
  -d '{"username":"demo","password":"replace-me"}'
```

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "expiresAt": "2026-11-28T15:30:00.1234567+00:00"
}
```

Tokens last `Jwt:ExpiryMinutes` (default 60).

### GET /api/aggregate

| Parameter | Required | Allowed values | Default |
| --- | --- | --- | --- |
| `city` | one of `city` / `query` | any text. Used by Weather | none |
| `query` | one of `city` / `query` | any text. Used by News and Spotify | none |
| `category` | no | `weather`, `news`, `music` (case-insensitive) | all sources |
| `from` | no | date or date-time, inclusive. Use ISO 8601 with `Z` or an offset | none |
| `to` | no | date or date-time, inclusive. A date-only value means 00:00 of that day, so use the next day to include the whole day. Must not be before `from` | none |
| `sortBy` | no | `date`, `title` | `date` |
| `order` | no | `asc`, `desc` | `desc` for date, `asc` for title |

```bash
curl "http://localhost:5175/api/aggregate?city=athens&query=coldplay&sortBy=date" \
  -H "Authorization: Bearer $TOKEN"
```

```json
{
  "totalItems": 3,
  "items": [
    {
      "source": "Weather",
      "category": "weather",
      "title": "Athens: 18°C, clear sky",
      "description": "Feels like 17°C, humidity 62%, wind 3.1 m/s",
      "date": "2026-11-28T12:41:00+00:00",
      "url": "https://openweathermap.org/city/264371"
    },
    {
      "source": "News",
      "category": "news",
      "title": "Coldplay announce new tour dates",
      "description": "The band will play 12 cities next summer.",
      "date": "2026-11-27T09:15:00+00:00",
      "url": "https://example.com/coldplay-tour"
    },
    {
      "source": "Spotify",
      "category": "music",
      "title": "Yellow",
      "description": "Coldplay — Parachutes",
      "date": "2000-07-10T00:00:00+00:00",
      "url": "https://open.spotify.com/track/..."
    }
  ],
  "sources": [
    { "name": "Weather", "status": "ok", "itemCount": 1, "error": null },
    { "name": "News", "status": "cached", "itemCount": 1, "error": null },
    { "name": "Spotify", "status": "stale", "itemCount": 1, "error": "Source unavailable" }
  ]
}
```

Source statuses:

| Status | Meaning |
| --- | --- |
| `ok` | Fetched live from the external API |
| `cached` | Served from the cache, no external call |
| `stale` | The live call failed, so the last good result (up to 24 h old) was returned |
| `unavailable` | The live call failed and there is no stale copy. No items, `error` is set |
| `skipped` | The input this source needs was not provided (`city` for Weather, `query` for News and Spotify) |

The response is 200 even when every source fails. Check `sources`.

Rate limit: each user can make 10 requests per 60 seconds (fixed window, counted per user from the token's `sub` claim). Further requests in the same window get 429 Too Many Requests, with no body and no `Retry-After` header. Only this endpoint is limited. The window resets all at once, so up to 20 requests can land in a short burst across a window boundary.

Invalid input returns 400 with ProblemDetails, for example `?city=athens&sortBy=price`. (Sending neither `city` nor `query` also returns 400.)

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "SortBy": ["SortBy must be date or title."]
  },
  "traceId": "00-..."
}
```

### GET /api/statistics

Per external API: request counts, failures, average time, and counts by speed bucket. Fast is under `Statistics:FastMs`, slow is over `Statistics:SlowMs`, average is in between (inclusive). All three APIs are always listed, with zeros if never called. Statistics are in memory and reset on restart.

```bash
curl http://localhost:5175/api/statistics -H "Authorization: Bearer $TOKEN"
```

```json
[
  {
    "api": "Weather",
    "totalRequests": 4,
    "failedRequests": 0,
    "averageMs": 178,
    "buckets": {
      "fast": { "count": 3, "averageMs": 120 },
      "average": { "count": 1, "averageMs": 350 },
      "slow": { "count": 0, "averageMs": 0 }
    }
  },
  { "api": "News", "totalRequests": 0, "...": "same shape, all zeros" },
  { "api": "Spotify", "totalRequests": 0, "...": "same shape, all zeros" }
]
```

## Configuration

Defaults live in `src/ApiAggregator/appsettings.json`. Keys not listed there fall back to the defaults in the options classes (`Models/*Options.cs`).

| Key | Default | Notes |
| --- | --- | --- |
| `Sources:Weather:BaseUrl` | `https://api.openweathermap.org/` | in appsettings |
| `Sources:Weather:Units` | `metric` | `metric`, `imperial` or `standard` (Kelvin) |
| `Sources:Weather:CacheMinutes` | `5` | cache TTL |
| `Sources:News:BaseUrl` | `https://newsapi.org/` | in appsettings |
| `Sources:News:Language` | `en` | NewsAPI language code |
| `Sources:News:MaxItems` | `10` | NewsAPI `pageSize` |
| `Sources:News:CacheMinutes` | `5` | cache TTL |
| `Sources:Spotify:BaseUrl` | `https://api.spotify.com/` | in appsettings |
| `Sources:Spotify:TokenUrl` | `https://accounts.spotify.com/api/token` | in appsettings |
| `Sources:Spotify:MaxItems` | `10` | track search `limit` |
| `Sources:Spotify:CacheMinutes` | `5` | cache TTL |
| `Aggregation:StaleHours` | `24` | how long the fallback copy is kept |
| `Statistics:FastMs` | `200` | below this is fast |
| `Statistics:SlowMs` | `500` | above this is slow |
| `RateLimiting:PermitLimit` | `10` | requests per user per window on `/api/aggregate`. Must be above 0 |
| `RateLimiting:WindowSeconds` | `60` | window length. Must be above 0 |
| `Resilience:AttemptTimeout:Timeout` | `00:00:10` | per attempt |
| `Resilience:TotalRequestTimeout:Timeout` | `00:00:30` | all attempts together |
| `Jwt:Issuer` / `Jwt:Audience` | `ApiAggregator` | in appsettings |
| `Jwt:ExpiryMinutes` | `60` | 1 to 1440 |

The `Resilience` section is bound to the standard resilience handler (`Microsoft.Extensions.Http.Resilience`), so its other options (retry, circuit breaker) can be set the same way.

Note: the handler checks at startup that the circuit breaker's `SamplingDuration` (default 30 s) is at least twice `AttemptTimeout`. Raising `AttemptTimeout` above 15 s without also raising `Resilience:CircuitBreaker:SamplingDuration` makes the app fail at startup.

## Adding a new source

1. Write one class that implements `IExternalSource`. It takes a typed `HttpClient` and its own options in the constructor.

```csharp
public interface IExternalSource
{
    string Name { get; }              // "Weather", "News" or "Spotify"
    string Category { get; }          // "weather", "news" or "music"
    TimeSpan CacheDuration { get; }

    // The input this source needs (city or query). Null or blank means the source is skipped.
    string? SelectInput(AggregateQuery query);

    Task<IReadOnlyList<AggregatedItem>> FetchAsync(string input, CancellationToken ct);
}
```

1. Add an options class in `Models/` and bind a config section in `Program.cs`:

```csharp
builder.Services.Configure<MySourceOptions>(builder.Configuration.GetSection("Sources:MySource"));
```

1. Register it with one line in `Program.cs`. This sets up the typed client, the resilience handler and the timing handler, so statistics work with no extra code:

```csharp
builder.Services.AddExternalSource<MySource>("MySource", resilience);
```

Caching, fallback, parallel calls, sorting, the `/api/statistics` entry and the `category` filter then work without further changes. If the source uses a new category value, also add it to the allowed list in `Models/AggregateQuery.cs`.

## Architecture

```mermaid
flowchart LR
    Client -->|"Bearer JWT"| AggCtl[AggregationController]
    Client -->|"Bearer JWT"| Stats[StatisticsController]
    AggCtl --> Agg[AggregationService]
    Agg --> Cache[(IMemoryCache)]
    Agg -->|"parallel, on cache miss"| Src["Sources: Weather, News, Spotify"]
    Src --> Http[Typed HttpClient]
    Http --> Res[Resilience handler]
    Res --> Timing[TimingHandler]
    Timing --> Ext[External API]
    Timing --> Store[(StatisticsStore)]
    Stats --> Store
```

The controllers are `AuthController` (anonymous), `AggregationController` and `StatisticsController`. A fallback authorization policy requires a valid JWT on everything else.

## Tests

`dotnet test` runs the xUnit project in `tests/ApiAggregator.Tests`.

Unit tests:

- `AggregationServiceTests`: caching, stale fallback, one source failing, skipped sources, category selection, date filter, sorting
- `WeatherSourceTests`, `NewsSourceTests`, `SpotifySourceTests`: response mapping, request parameters, Spotify date parsing and token caching
- `StatisticsStoreTests`: concurrent totals, bucket boundaries, rounding, uncalled APIs
- `TimingHandlerTests`: success, server error and exception are recorded correctly

Integration tests (the real app through `WebApplicationFactory`, with a fake source replacing the real ones):

- `AuthTests`: valid login, wrong password (401), empty fields (400), no token (401), valid token (200)
- `AggregateEndpointTests`: invalid queries return 400 ProblemDetails, a valid query returns 200 with lowercase status values, the request after the rate limit returns 429
