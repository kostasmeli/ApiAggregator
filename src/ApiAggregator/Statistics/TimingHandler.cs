using System.Diagnostics;

namespace ApiAggregator.Statistics;

// Registered INSIDE the resilience handler, so every retry is counted as its own call.
public class TimingHandler(StatisticsStore store, string apiName) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var start = Stopwatch.GetTimestamp();
        var failed = true; // stays true if SendAsync throws
        try
        {
            var response = await base.SendAsync(request, ct);
            failed = !response.IsSuccessStatusCode;
            return response;
        }
        finally
        {
            store.Record(apiName, Stopwatch.GetElapsedTime(start).TotalMilliseconds, failed);
        }
    }
}
