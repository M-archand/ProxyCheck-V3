using System.Net;
using NSubstitute;

namespace ProxyCheck.Tests;

public class CacheFailureTest
{
    private const string Json = """
        {
            "status": "ok",
            "8.8.8.8": { "detections": { "proxy": true } },
            "1.1.1.1": { "detections": { "proxy": false } },
            "test@example.com": { "detections": { "disposable": true } },
            "other@example.com": { "detections": { "disposable": false } }
        }
        """;

    private static readonly string[] Addresses = ["8.8.8.8", "1.1.1.1", "test@example.com", "other@example.com"];

    [Theory]
    [InlineData("get 8.8.8.8", true)]
    [InlineData("get 1.1.1.1", false)]
    [InlineData("get test@example.com", true)]
    [InlineData("get other@example.com", false)]
    [InlineData("set 8.8.8.8", false)]
    [InlineData("set 1.1.1.1", true)]
    [InlineData("set test@example.com", false)]
    [InlineData("set other@example.com", true)]
    public async Task FirstFailureEndsTheUseOfTheCacheButKeepsTheAnswer(string failingCall, bool throwsAtOnce)
    {
        // Arrange
        // Nobody cancels the token, so this exception is a failure of the cache and not a cancellation.
        var failure = new OperationCanceledException("The cache timed out.");
        var isDown = true;
        var cache = new DelegateCache((call, _) =>
        {
            if (!isDown || call != failingCall)
                return Task.CompletedTask;

            if (throwsAtOnce)
                throw failure;

            return Task.FromException(failure);
        });
        var client = new ProxyCheckClient(new RecordingHandler(() => Json).CreateFactory(), cacheProvider: cache);
        string[] allCalls = [.. Addresses.Select(a => $"get {a}"), .. Addresses.Select(a => $"set {a}")];

        // Act
        var first = await client.QueryAsync(Addresses, cancellationToken: TestContext.Current.CancellationToken);
        var firstCalls = cache.Calls.ToArray();
        isDown = false;
        cache.Calls.Clear();
        var second = await client.QueryAsync(Addresses, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Same(failure, first.CacheException);
        Assert.Equal(allCalls[..(Array.IndexOf(allCalls, failingCall) + 1)], firstCalls);
        AssertComplete(first);

        Assert.Null(second.CacheException);
        Assert.Equal(allCalls, cache.Calls);
        AssertComplete(second);
    }

    [Fact]
    public async Task HitsBeforeAFailureStayValid()
    {
        // Arrange
        var hit = IPAddress.Parse("8.8.8.8");
        var miss = IPAddress.Parse("1.1.1.1");
        var cached = IpResult.FromJson("""{ "detections": { "vpn": true } }""");
        var failure = new IOException("The cache is down.");
        var cache = Substitute.For<IProxyCheckCacheProvider>();
        cache.GetAsync(hit, Arg.Any<ProxyCheckRequestOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromResult<IpResult?>(cached));
        cache.GetAsync(miss, Arg.Any<ProxyCheckRequestOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<IpResult?>(failure));
        var handler = new RecordingHandler(() => Json);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);

        // Act
        var result = await client.QueryAsync([hit, miss], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("ips=1.1.1.1", Assert.Single(handler.Requests).Body);
        Assert.Equal(2, result.Results.Count);
        Assert.Same(cached, result.Results[hit]);
        Assert.False(result.Results[miss].Detections?.Proxy);
        Assert.Same(failure, result.CacheException);
    }

    [Fact]
    public async Task FailedQueryNamesOnlyItsOwnCause()
    {
        // Arrange
        var cache = new DelegateCache((_, _) => throw new IOException("The cache is down."));
        var handler = new RecordingHandler(
            () => """{ "status": "denied", "message": "Your access has been blocked." }""",
            HttpStatusCode.Forbidden);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);

        // Act
        var exception = await Assert.ThrowsAsync<ProxyCheckException>(
            () => client.QueryAsync("8.8.8.8", cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("get 8.8.8.8", Assert.Single(cache.Calls));
        Assert.Equal(StatusResult.Denied, exception.Status);
        Assert.Null(exception.InnerException);
        Assert.DoesNotContain("The cache is down.", exception.ToString());
    }

    [Fact]
    public async Task HitsAndMissesOfABatchAreAllReturned()
    {
        // Arrange
        // Each answer has only the addresses of its own request, so the other results can only come from the cache.
        var answers = new Queue<string>(
        [
            """
            {
                "status": "ok",
                "8.8.8.8": { "detections": { "proxy": true } },
                "test@example.com": { "detections": { "disposable": true } }
            }
            """,
            """
            {
                "status": "ok",
                "1.1.1.1": { "detections": { "proxy": false } },
                "other@example.com": { "detections": { "disposable": false } }
            }
            """
        ]);
        var handler = new RecordingHandler(answers.Dequeue);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());

        // Act
        await client.QueryAsync(["8.8.8.8", "test@example.com"],
            cancellationToken: TestContext.Current.CancellationToken);
        var result = await client.QueryAsync(Addresses, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            ["ips=8.8.8.8,test@example.com", "ips=1.1.1.1,other@example.com"],
            handler.Requests.Select(r => r.Body));
        AssertComplete(result);
        Assert.Null(result.CacheException);
    }

    private static void AssertComplete(ProxyCheckResult result)
    {
        Assert.Equal(StatusResult.OK, result.Status);
        Assert.Equal(2, result.Results.Count);
        Assert.True(result.Results[IPAddress.Parse("8.8.8.8")].Detections?.Proxy);
        Assert.False(result.Results[IPAddress.Parse("1.1.1.1")].Detections?.Proxy);
        Assert.Equal(2, result.EmailResults.Count);
        Assert.True(result.EmailResults["test@example.com"].Detections?.Disposable);
        Assert.False(result.EmailResults["other@example.com"].Detections?.Disposable);
    }
}
