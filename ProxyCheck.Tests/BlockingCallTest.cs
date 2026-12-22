using System.Net;

namespace ProxyCheck.Tests;

public class BlockingCallTest
{
    private const string Json = """
        {
            "status": "ok",
            "8.8.8.8": { "detections": { "proxy": true } },
            "test@example.com": { "detections": { "disposable": true } }
        }
        """;

    // Only one call waits per case. After the first real wait, the rest of the query runs without the context, so a
    // later await could not post to it any more.
    [Theory]
    [InlineData("string", "get 8.8.8.8")]
    [InlineData("string", "request")]
    [InlineData("string", "set 8.8.8.8")]
    [InlineData("IPAddress", "get 8.8.8.8")]
    [InlineData("IPAddress", "request")]
    [InlineData("IPAddress", "set 8.8.8.8")]
    [InlineData("string[]", "get 8.8.8.8")]
    [InlineData("string[]", "get test@example.com")]
    [InlineData("string[]", "request")]
    [InlineData("string[]", "set 8.8.8.8")]
    [InlineData("string[]", "set test@example.com")]
    [InlineData("IPAddress[]", "get 8.8.8.8")]
    [InlineData("IPAddress[]", "request")]
    [InlineData("IPAddress[]", "set 8.8.8.8")]
    public void BlockingCallNeverNeedsTheCallingThread(string overload, string waitingCall)
    {
        // Arrange
        var waits = 0;
        var cache = new DelegateCache(WaitOnce);
        var handler = new DelegateHandler((_, cancellationToken) => Answer(WaitOnce("request", cancellationToken)));
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);
        var context = new CountingContext();
        var cancellationToken = TestContext.Current.CancellationToken;
        var ip = IPAddress.Parse("8.8.8.8");

        // Act
        var result = Block(context, () => overload switch
        {
            "string" => client.QueryAsync("8.8.8.8", cancellationToken: cancellationToken),
            "IPAddress" => client.QueryAsync(ip, cancellationToken: cancellationToken),
            "string[]" => client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: cancellationToken),
            "IPAddress[]" => client.QueryAsync([ip], cancellationToken: cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(overload), overload, null)
        });

        // Assert
        Assert.True(result.Results[ip].Detections?.Proxy);
        Assert.Null(result.CacheException);
        Assert.Equal(1, waits);
        Assert.Equal(0, context.Posts);

        Task WaitOnce(string call, CancellationToken token)
        {
            if (call != waitingCall)
                return Task.CompletedTask;

            waits++;
            return Task.Delay(TimeSpan.FromMilliseconds(20), token);
        }
    }

    private static async Task<HttpResponseMessage> Answer(Task wait)
    {
        await wait.ConfigureAwait(false);
        return new HttpResponseMessage { Content = new StringContent(Json) };
    }

    private static ProxyCheckResult Block(SynchronizationContext context, Func<Task<ProxyCheckResult>> query)
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            return query().GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
