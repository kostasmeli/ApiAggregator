using ApiAggregator.Models;
using ApiAggregator.Sources;
using ApiAggregator.Statistics;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Controllers;

[ApiController]
public class StatisticsController(StatisticsStore store, IEnumerable<IExternalSource> sources) : ControllerBase
{
    [HttpGet("/api/statistics")]
    public IReadOnlyList<ApiStatistics> Get() => store.Snapshot(sources.Select(s => s.Name));
}
