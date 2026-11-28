using System.Net;

namespace ApiAggregator.Tests.Fakes;

public class FakeHttpMessageHandler(
    HttpStatusCode status = HttpStatusCode.OK,
    Exception? exception = null,
    Func<HttpRequestMessage, HttpResponseMessage>? responder = null)
    : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        exception is not null
            ? throw exception
            : Task.FromResult(responder?.Invoke(request) ?? new HttpResponseMessage(status));
}
