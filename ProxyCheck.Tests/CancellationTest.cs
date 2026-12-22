using System.Net;
using NSubstitute;

namespace ProxyCheck.Tests;

public class CancellationTest
{
    private const string Json = """
        {
            "status": "ok",
            "8.8.8.8": { "detections": { "proxy": true } },
            "test@example.com": { "detections": { "disposable": true } }
        }
        """;

    [Theory]
    [InlineData("string")]
    [InlineData("IPAddress")]
    [InlineData("string[]")]
    [InlineData("IPAddress[]")]
    public async Task CancelledTokenStopsAQueryThatTheCacheCouldAnswer(string overload)
    {
        // Arrange
        using var source = CreateSource();
        var handler = new RecordingHandler(() => Json);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());
        await Query(client, overload, source.Token);
        await source.CancelAsync();

        // Act
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            () => Query(client, overload, source.Token));
        await Query(client, overload, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(source.Token, exception.CancellationToken);
        // The last query sent no request either, so the cache really had every address.
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("string")]
    [InlineData("IPAddress")]
    [InlineData("string[]")]
    [InlineData("IPAddress[]")]
    public async Task CancellingDuringTheRequestThrows(string overload)
    {
        // Arrange
        using var source = CreateSource();
        var handler = new DelegateHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("The wait has no end.");
        });
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var query = Query(client, overload, source.Token);
        var wasCompleted = query.IsCompleted;
        await source.CancelAsync();

        // Assert
        // The limit is outside the handler. An exception that the handler throws after the token was cancelled would
        // look like a cancellation, even if the token never reached the handler.
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            () => query.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.False(wasCompleted);
        Assert.Equal(source.Token, exception.CancellationToken);
        Assert.Equal(1, handler.Requests);
    }

    [Theory]
    [InlineData("get 8.8.8.8", false)]
    [InlineData("get 8.8.8.8", true)]
    [InlineData("get test@example.com", false)]
    [InlineData("get test@example.com", true)]
    [InlineData("set 8.8.8.8", false)]
    [InlineData("set 8.8.8.8", true)]
    [InlineData("set test@example.com", false)]
    [InlineData("set test@example.com", true)]
    public async Task CancellingDuringACacheCallThrows(string failingCall, bool hidesTheCancellation)
    {
        // Arrange
        using var source = CreateSource();
        CancellationToken? received = null;
        var cache = new DelegateCache(async (call, cancellationToken) =>
        {
            if (call != failingCall)
                return;

            // An assertion in here has no effect, because the client treats its exception as a failure of the cache.
            received = cancellationToken;
            await source.CancelAsync();
            throw hidesTheCancellation
                ? new IOException("The connection was closed.")
                : new OperationCanceledException(source.Token);
        });
        var client = new ProxyCheckClient(new RecordingHandler(() => Json).CreateFactory(), cacheProvider: cache);

        // Act
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: source.Token));

        // Assert
        Assert.Equal(source.Token, exception.CancellationToken);
        Assert.Equal(source.Token, received);
        Assert.Equal(failingCall, cache.Calls[^1]);
    }

    [Theory]
    [InlineData("get 8.8.8.8")]
    [InlineData("set 8.8.8.8")]
    public async Task CancellingBetweenTwoCacheCallsThrows(string lastCall)
    {
        // Arrange
        using var source = CreateSource();
        var cache = new DelegateCache(async (call, _) =>
        {
            if (call == lastCall)
                await source.CancelAsync();
        });
        var client = new ProxyCheckClient(new RecordingHandler(() => Json).CreateFactory(), cacheProvider: cache);

        // Act
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: source.Token));

        // Assert
        Assert.Equal(source.Token, exception.CancellationToken);
        Assert.Equal(lastCall, cache.Calls[^1]);
    }

    [Fact]
    public async Task CancelledTokenSendsNoRequest()
    {
        // Arrange
        using var source = CreateSource();
        await source.CancelAsync();
        var handler = new DelegateHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage { Content = new StringContent(Json) }));
        var factory = handler.CreateFactory();
        factory.ClearReceivedCalls();
        var client = new ProxyCheckClient(factory);

        // Act
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.QueryAsync("8.8.8.8", cancellationToken: source.Token));

        // Assert
        Assert.Equal(source.Token, exception.CancellationToken);
        Assert.Empty(factory.ReceivedCalls());
        Assert.Equal(0, handler.Requests);
    }

    [Fact]
    public async Task CancellationWinsOverATimeout()
    {
        // Arrange
        using var source = CreateSource();
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient().Returns(_ => new TimedOutClient(source));
        var client = new ProxyCheckClient(factory);

        // Act
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            () => client.QueryAsync("8.8.8.8", cancellationToken: source.Token));

        // Assert
        Assert.Equal(source.Token, exception.CancellationToken);
    }

    private static CancellationTokenSource CreateSource()
        => CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

    private static Task<ProxyCheckResult> Query(ProxyCheckClient client, string overload,
        CancellationToken cancellationToken)
        => overload switch
        {
            "string" => client.QueryAsync("8.8.8.8", cancellationToken: cancellationToken),
            "IPAddress" => client.QueryAsync(IPAddress.Parse("8.8.8.8"), cancellationToken: cancellationToken),
            "string[]" => client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: cancellationToken),
            "IPAddress[]" => client.QueryAsync([IPAddress.Parse("8.8.8.8")], cancellationToken: cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(overload), overload, null)
        };

    // Fails like an HttpClient whose timeout ended just before the caller cancelled the token.
    private sealed class TimedOutClient(CancellationTokenSource source) : HttpClient
    {
        public override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await source.CancelAsync();
            throw new TaskCanceledException("The timeout ended.", new TimeoutException());
        }
    }
}
