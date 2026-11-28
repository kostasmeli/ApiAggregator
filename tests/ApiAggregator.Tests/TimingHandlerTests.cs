using System.Net;
using ApiAggregator.Models;
using ApiAggregator.Statistics;
using ApiAggregator.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Tests;

public class TimingHandlerTests
{
    private readonly StatisticsStore _store = new(Options.Create(new StatisticsOptions()));

    private HttpMessageInvoker Invoker(FakeHttpMessageHandler inner) =>
        new(new TimingHandler(_store, "News") { InnerHandler = inner });

    private ApiStatistics Stats => _store.Snapshot(["News"])[0];

    [Fact]
    public async Task Success_IsRecorded()
    {
        await Invoker(new FakeHttpMessageHandler()).SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://x"), CancellationToken.None);

        Assert.Equal(1, Stats.TotalRequests);
        Assert.Equal(0, Stats.FailedRequests);
    }

    [Fact]
    public async Task ServerError_IsRecordedAsFailed()
    {
        await Invoker(new FakeHttpMessageHandler(HttpStatusCode.InternalServerError))
            .SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://x"), CancellationToken.None);

        Assert.Equal(1, Stats.TotalRequests);
        Assert.Equal(1, Stats.FailedRequests);
    }

    [Fact]
    public async Task Exception_IsRecordedAsFailed_AndRethrown()
    {
        var invoker = Invoker(new FakeHttpMessageHandler(exception: new HttpRequestException("boom")));

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://x"), CancellationToken.None));

        Assert.Equal(1, Stats.TotalRequests);
        Assert.Equal(1, Stats.FailedRequests);
    }
}
