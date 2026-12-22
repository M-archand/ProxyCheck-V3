using NSubstitute;

namespace ProxyCheck.Tests;

/// <summary>
/// Runs a delegate for each request, so that a test can let the request wait or fail. It never opens a connection
/// </summary>
public sealed class DelegateHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    : HttpMessageHandler
{
    public int Requests { get; private set; }

    /// <summary>
    /// Creates a factory with a new HttpClient per call, because the client disposes it after every query. Without a
    /// timeout, the HttpClient waits without end
    /// </summary>
    public IHttpClientFactory CreateFactory(TimeSpan? timeout = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient().Returns(_ => new HttpClient(this, disposeHandler: false)
        {
            Timeout = timeout ?? Timeout.InfiniteTimeSpan
        });
        return factory;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests++;
        return send(request, cancellationToken);
    }
}
