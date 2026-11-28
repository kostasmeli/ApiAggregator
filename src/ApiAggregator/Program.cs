using System.Text.Json;
using System.Text.Json.Serialization;
using ApiAggregator.Auth;
using ApiAggregator.Models;
using ApiAggregator.Services;
using ApiAggregator.Statistics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddJwtAuth();
builder.Services.AddMemoryCache();
builder.Services.Configure<AggregationOptions>(builder.Configuration.GetSection("Aggregation"));
builder.Services.Configure<StatisticsOptions>(builder.Configuration.GetSection("Statistics"));
builder.Services.AddSingleton<StatisticsStore>();
builder.Services.AddScoped<AggregationService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;
