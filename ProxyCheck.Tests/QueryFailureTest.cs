using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using NSubstitute;

namespace ProxyCheck.Tests;

public class QueryFailureTest
{
    private const string ApiKey = "test-api-key";

    // No denied answer was recorded, so this one follows the documentation of the API. The documentation does not say
    // whether such an answer can have entries. This one has an entry, to check that it is not stored.
    private const string DeniedJson = """
        {
            "status": "denied",
            "message": "Your access has been blocked.",
            "8.8.8.8": { "detections": { "proxy": false } }
        }
        """;

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task DeniedQueryThrowsAndStoresNothing(HttpStatusCode statusCode)
    {
        // Arrange
        var handler = new RecordingHandler(() => DeniedJson, statusCode);
        var cache = Substitute.For<IProxyCheckCacheProvider>();

        // Act
        var exception = await QueryAndFail(handler.CreateFactory(), cache);

        // Assert
        Assert.Equal(StatusResult.Denied, exception.Status);
        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Equal("Your access has been blocked.", exception.ApiMessage);
        Assert.Contains($"HTTP {(int)statusCode}", exception.Message);
        Assert.Contains("Your access has been blocked.", exception.Message);
        Assert.Null(exception.InnerException);
        Assert.Equal("GetAsync", Assert.Single(cache.ReceivedCalls()).GetMethodInfo().Name);
    }

    [Theory]
    [InlineData("<html><body>Bad Gateway</body></html>", 502, typeof(JsonException))]
    [InlineData("", 520, typeof(JsonException))]
    [InlineData("null", 200, typeof(JsonException))]
    [InlineData("[]", 200, typeof(JsonException))]
    [InlineData("""{ "status": "ok", "8.8.8.8": { "detections": """, 200, typeof(JsonException))]
    [InlineData("""{ "status": "ok", "8.8.8.8": { "\ud800": 1 } }""", 200, typeof(InvalidOperationException))]
    public async Task UnreadableAnswerThrowsWithTheStatusCode(string body, int statusCode, Type innerType)
    {
        // Arrange
        var handler = new RecordingHandler(() => body, (HttpStatusCode)statusCode);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory());

        // Assert
        Assert.Null(exception.Status);
        Assert.Equal((HttpStatusCode)statusCode, exception.StatusCode);
        Assert.Null(exception.ApiMessage);
        Assert.Contains($"HTTP {statusCode}", exception.Message);
        Assert.DoesNotContain("<html>", exception.Message);
        Assert.IsType(innerType, exception.InnerException);
    }

    [Theory]
    [InlineData("""{ "8.8.8.8": { "detections": { "proxy": false } } }""", null)]
    [InlineData("""{ "status": "new", "message": "A new status." }""", "A new status.")]
    [InlineData("""{ "status": "OK" }""", null)]
    [InlineData("""{ "status": 5, "message": "A number." }""", "A number.")]
    [InlineData("""{ "status": null }""", null)]
    public async Task UnknownStatusThrowsWithTheStatusCode(string json, string? message)
    {
        // Arrange
        var handler = new RecordingHandler(() => json);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory());

        // Assert
        Assert.Null(exception.Status);
        Assert.Equal(HttpStatusCode.OK, exception.StatusCode);
        Assert.Equal(message, exception.ApiMessage);
        Assert.Contains("HTTP 200", exception.Message);
        Assert.EndsWith(message ?? "(HTTP 200).", exception.Message);
        Assert.Null(exception.InnerException);
    }

    [Fact]
    public async Task StatusOfTheBodyDecidesAndNotTheStatusCode()
    {
        // Arrange
        var handler = new RecordingHandler(
            () => """{ "status": "ok", "8.8.8.8": { "detections": { "proxy": true } } }""",
            HttpStatusCode.InternalServerError);
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var result = await client.QueryAsync("8.8.8.8", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(StatusResult.OK, result.Status);
        Assert.True(result.Results[IPAddress.Parse("8.8.8.8")].Detections?.Proxy);
    }

    [Fact]
    public async Task TimeoutNamesTheCause()
    {
        // Arrange
        // The wait has an end, so the test fails instead of hanging when the timeout does not work.
        var handler = new DelegateHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            throw new InvalidOperationException("The timeout did not end the request.");
        });

        // Act
        var exception = await QueryAndFail(handler.CreateFactory(TimeSpan.FromMilliseconds(50)));

        // Assert
        Assert.Contains("timed out", exception.Message);
        Assert.IsType<TimeoutException>(exception.InnerException?.InnerException);
        AssertNoAnswer(exception);
    }

    [Fact]
    public async Task TimeoutDuringATransportErrorNamesTheCause()
    {
        // Arrange
        // HttpClient creates the outer exception. It does the same when a connection fails while the timeout ends.
        var handler = new DelegateHandler(async (_, cancellationToken) =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            }
            catch (OperationCanceledException e)
            {
                throw new HttpRequestException("The upstream call was aborted.", e);
            }

            throw new InvalidOperationException("The timeout did not end the request.");
        });

        // Act
        var exception = await QueryAndFail(handler.CreateFactory(TimeSpan.FromMilliseconds(50)));

        // Assert
        Assert.Equal("The request to proxycheck.io timed out.", exception.Message);
        var cancellation = Assert.IsType<TaskCanceledException>(exception.InnerException);
        Assert.IsType<HttpRequestException>(cancellation.InnerException);
        AssertNoAnswer(exception);
    }

    [Fact]
    public async Task TimeoutOfAHandlerNamesTheCause()
    {
        // Arrange
        var original = new TimeoutException("The handler stopped waiting.");
        var handler = new DelegateHandler((_, _) => throw original);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory());

        // Assert
        Assert.Equal("The request to proxycheck.io timed out.", exception.Message);
        Assert.Same(original, exception.InnerException);
        AssertNoAnswer(exception);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OtherCancellationIsNoTimeout(bool containsAnIOException)
    {
        // Arrange
        // HttpClient throws such exceptions when other code cancels or disposes it. If the request was already sent, the
        // exception contains the IOException of the connection.
        const string text = "The request was stopped.";
        var original = new OperationCanceledException(text, containsAnIOException ? new IOException(text) : null);
        var handler = new DelegateHandler((_, _) => throw original);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory());

        // Assert
        Assert.Equal("The request to proxycheck.io failed: The request was stopped.", exception.Message);
        Assert.Same(original, exception.InnerException);
        AssertNoAnswer(exception);
    }

    [Fact]
    public async Task TransportErrorNamesTheCause()
    {
        // Arrange
        var original = new HttpRequestException("Connection refused");
        var handler = new DelegateHandler((_, _) => throw original);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory());

        // Assert
        Assert.Equal("The request to proxycheck.io failed: Connection refused", exception.Message);
        Assert.Same(original, exception.InnerException);
        AssertNoAnswer(exception);
    }

    [Fact]
    public async Task CauseInsideATransportErrorIsNamed()
    {
        // Arrange
        // The empty stream ends at once, as if the server ended the TLS handshake.
        var factory = CreateRealFactory(() => new MemoryStream());

        // Act
        var exception = await QueryAndFail(factory);

        // Assert
        var original = Assert.IsType<HttpRequestException>(exception.InnerException);
        var cause = original.GetBaseException().Message;
        // If the outer text had the cause too, this test would prove nothing.
        Assert.DoesNotContain(cause, original.Message);
        Assert.Contains(original.Message, exception.Message);
        Assert.Contains(cause, exception.Message);
        AssertNoAnswer(exception);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TimeoutOfTheOperatingSystemNamesTheCause(bool insideAnIOException)
    {
        // Arrange
        var timeout = new SocketException((int)SocketError.TimedOut);
        Exception original = insideAnIOException ? new IOException("The connection failed", timeout) : timeout;
        var factory = CreateRealFactory(() => throw original);

        // Act
        var exception = await QueryAndFail(factory);

        // Assert
        // The text of the socket error can have the words "timed out" too, so the whole message is compared.
        Assert.Equal("The request to proxycheck.io timed out.", exception.Message);
        Assert.Same(original, Assert.IsType<HttpRequestException>(exception.InnerException).InnerException);
        AssertNoAnswer(exception);
    }

    [Theory]
    [InlineData(SocketError.ConnectionRefused)]
    [InlineData(SocketError.TryAgain)]
    public async Task OtherSocketErrorIsNoTimeout(SocketError code)
    {
        // Arrange
        // Linux reports TryAgain when the DNS server does not answer, but also when it answers with an error. The library
        // cannot tell them apart, so neither counts as a timeout.
        var original = new SocketException((int)code);
        var factory = CreateRealFactory(() => throw original);

        // Act
        var exception = await QueryAndFail(factory);

        // Assert
        Assert.StartsWith("The request to proxycheck.io failed: ", exception.Message);
        Assert.Contains(original.Message, exception.Message);
        Assert.Same(original, Assert.IsType<HttpRequestException>(exception.InnerException).InnerException);
        AssertNoAnswer(exception);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException), true)]
    [InlineData(typeof(InvalidOperationException), false)]
    [InlineData(typeof(HttpRequestException), false)]
    public async Task ErrorOfAHandlerKeepsItsText(Type type, bool olderSocketTimeout)
    {
        // Arrange
        // An open circuit breaker can put an older timeout into its own exception, although it sends no request.
        Exception older = olderSocketTimeout
            ? new HttpRequestException("Older error", new SocketException((int)SocketError.TimedOut))
            : new TimeoutException("Older timeout");
        var original = (Exception)Activator.CreateInstance(type, "The circuit is open.", older)!;
        var handler = new DelegateHandler((_, _) => throw original);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory());

        // Assert
        Assert.StartsWith("The request to proxycheck.io failed: The circuit is open.", exception.Message);
        Assert.Same(original, exception.InnerException);
        AssertNoAnswer(exception);
    }

    [Fact]
    public async Task ErrorOfTheClientFactoryIsWrapped()
    {
        // Arrange
        var original = new InvalidOperationException("No client");
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient().Returns(_ => throw original);

        // Act
        var exception = await QueryAndFail(factory);

        // Assert
        Assert.Contains("No client", exception.Message);
        Assert.Same(original, exception.InnerException);
        AssertNoAnswer(exception);
    }

    [Fact]
    public async Task CachedResultsSurviveARefusedQuery()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache();
        var ip = IPAddress.Parse("8.8.8.8");
        var cached = IpResult.FromJson("""{ "detections": { "proxy": true } }""");
        await cache.SetAsync(ip, new ProxyCheckRequestOptions(), cached, cancellationToken);
        var handler = new RecordingHandler(() => DeniedJson, HttpStatusCode.TooManyRequests);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);

        // Act
        var exception = await QueryAndFail(handler.CreateFactory(), cache, "8.8.8.8", "1.1.1.1");
        var result = await client.QueryAsync("8.8.8.8", cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(StatusResult.Denied, exception.Status);
        Assert.Same(cached, result.Results[ip]);
        Assert.Equal("ips=1.1.1.1", Assert.Single(handler.Requests).Body);
    }

    // The real handler creates the exceptions here, so they are nested as in production. The callback replaces the
    // connection, so no connection is opened and no name is looked up.
    private static IHttpClientFactory CreateRealFactory(Func<Stream> connect)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient().Returns(_ => new HttpClient(new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectCallback = (_, _) => ValueTask.FromResult(connect())
        }));
        return factory;
    }

    private static void AssertNoAnswer(ProxyCheckException exception)
    {
        Assert.Null(exception.Status);
        Assert.Null(exception.StatusCode);
        Assert.Null(exception.ApiMessage);
    }

    // Every failure goes through this method, so each one is checked for the API key and for a second wrapping.
    private static async Task<ProxyCheckException> QueryAndFail(IHttpClientFactory factory,
        IProxyCheckCacheProvider? cache = null, params string[] addresses)
    {
        if (addresses.Length == 0)
            addresses = ["8.8.8.8"];

        var client = new ProxyCheckClient(factory, ApiKey, cache);
        var exception = await Assert.ThrowsAsync<ProxyCheckException>(
            () => client.QueryAsync(addresses, cancellationToken: TestContext.Current.CancellationToken));

        Assert.DoesNotContain(ApiKey, exception.ToString());
        for (var inner = exception.InnerException; inner != null; inner = inner.InnerException)
            Assert.IsNotType<ProxyCheckException>(inner);

        return exception;
    }
}
