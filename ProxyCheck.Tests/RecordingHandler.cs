using System.Net;
using NSubstitute;

namespace ProxyCheck.Tests;

/// <summary>
/// Reads each request while it is sent, because the client disposes the content afterwards, and creates a new
/// response per call. It never opens a connection
/// </summary>
public sealed class RecordingHandler(Func<string> createJson, HttpStatusCode statusCode = HttpStatusCode.OK)
    : HttpMessageHandler
{
    public List<(string Url, string Body)> Requests { get; } = [];

    /// <summary>
    /// Creates a factory with a new HttpClient per call, because the client disposes it after every query
    /// </summary>
    public IHttpClientFactory CreateFactory()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient().Returns(_ => new HttpClient(this, disposeHandler: false));
        return factory;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        Requests.Add((request.RequestUri!.ToString(), WebUtility.UrlDecode(body)));

        return new HttpResponseMessage(statusCode) { Content = new StringContent(createJson()) };
    }
}
