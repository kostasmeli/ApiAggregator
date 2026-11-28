using System.Net;

namespace ApiAggregator.Tests.Fakes;

public class FakeHttpMessageHandler(HttpStatusCode status = HttpStatusCode.OK, Exception? exception = null)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        exception is not null
            ? throw exception
            : Task.FromResult(new HttpResponseMessage(status));
}
