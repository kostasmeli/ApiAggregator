using ApiAggregator.Models;
using ApiAggregator.Services;
using Microsoft.AspNetCore.Mvc;

namespace ApiAggregator.Controllers;

[ApiController]
public class AggregationController(AggregationService service) : ControllerBase
{
    // [ApiController] returns a 400 ValidationProblemDetails automatically when the query is invalid.
    [HttpGet("/api/aggregate")]
    public Task<AggregationResponse> Get([FromQuery] AggregateQuery request, CancellationToken ct) =>
        service.AggregateAsync(request, ct);
}
