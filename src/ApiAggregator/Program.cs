using System.Text.Json;
using System.Text.Json.Serialization;
using ApiAggregator.Auth;
using ApiAggregator.Models;
using ApiAggregator.Services;
using ApiAggregator.Sources;
using ApiAggregator.Statistics;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((document, _, _) =>
{
    // Lets Scalar show an auth box where the JWT from /auth/token is pasted.
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
    {
        ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" }
    };
    document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
    return Task.CompletedTask;
}));
builder.Services.AddProblemDetails();
builder.Services.AddJwtAuth();
builder.Services.AddMemoryCache();
builder.Services.Configure<AggregationOptions>(builder.Configuration.GetSection("Aggregation"));
builder.Services.Configure<StatisticsOptions>(builder.Configuration.GetSection("Statistics"));
builder.Services.AddSingleton<StatisticsStore>();
builder.Services.Configure<RateLimitingOptions>(builder.Configuration.GetSection("RateLimiting"));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Fixed window per user.
    o.AddPolicy("aggregate", context =>
    {
        var limits = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
        var user = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub") ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(user, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limits.PermitLimit,
            Window = TimeSpan.FromSeconds(limits.WindowSeconds)
        });
    });
});
builder.Services.Configure<WeatherOptions>(builder.Configuration.GetSection("Sources:Weather"));
builder.Services.Configure<NewsOptions>(builder.Configuration.GetSection("Sources:News"));
builder.Services.Configure<SpotifyOptions>(builder.Configuration.GetSection("Sources:Spotify"));
builder.Services.AddScoped<AggregationService>();

var resilience = builder.Configuration.GetSection("Resilience");
builder.Services.AddExternalSource<WeatherSource>("Weather", resilience);
builder.Services.AddExternalSource<NewsSource>("News", resilience);
builder.Services.AddExternalSource<SpotifySource>("Spotify", resilience);
// Token client: resilient but not timed, so the token call isn't counted in statistics.
builder.Services.AddHttpClient(SpotifySource.AuthClientName).AddStandardResilienceHandler(resilience);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

app.Run();