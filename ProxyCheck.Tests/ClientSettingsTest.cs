using System.Net;
using NSubstitute;

namespace ProxyCheck.Tests;

public class ClientSettingsTest
{
    [Fact]
    public async Task ChangesDuringAQueryDoNotAffectIt()
    {
        // Arrange
        var lookup = new TaskCompletionSource<IpResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCache = Substitute.For<IProxyCheckCacheProvider>();
        firstCache
            .GetAsync(Arg.Any<IPAddress>(), Arg.Any<ProxyCheckRequestOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<IpResult?>(lookup.Task));
        firstCache.ClearReceivedCalls();
        var secondCache = Substitute.For<IProxyCheckCacheProvider>();

        ProxyCheckClient? client = null;
        var handler = new RecordingHandler(() =>
        {
            client!.DayLimit = 3;
            return """{ "status": "ok", "8.8.8.8": { "detections": { "proxy": true } } }""";
        });
        client = new ProxyCheckClient(handler.CreateFactory(), "one", firstCache) { DayLimit = 1 };
        var ip = IPAddress.Parse("8.8.8.8");
        IPAddress[] addresses = [ip];

        // Act
        var query = client.QueryAsync(addresses, cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(query.IsCompleted);
        client.ApiKey = "two";
        client.DayLimit = 2;
        client.IncludeNode = true;
        client.CacheProvider = secondCache;
        addresses[0] = IPAddress.Parse("1.1.1.1");
        lookup.SetResult(null);
        var result = await query;

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://proxycheck.io/v3/?key=one&ver=24-June-2026&days=1", request.Url);
        Assert.Equal("ips=8.8.8.8", request.Body);

        var write = Assert.Single(firstCache.ReceivedCalls(), call => call.GetMethodInfo().Name == "SetAsync");
        Assert.Equal(ip, write.GetArguments()[0]);
        Assert.Equal(new ProxyCheckRequestOptions { DayLimit = 1 }, write.GetArguments()[1]);
        Assert.Empty(secondCache.ReceivedCalls());

        // The request and the cache entry are fixed before the first await. Only the keys of the results show whether
        // the client copied the array.
        Assert.Equal(ip, Assert.Single(result.Results).Key);
    }

    [Fact]
    public async Task ChangesDuringAQueryDoNotAffectLaterCacheCalls()
    {
        // Arrange
        var lookup = new TaskCompletionSource<IpResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstCache = Substitute.For<IProxyCheckCacheProvider>();
        firstCache
            .GetAsync(Arg.Any<IPAddress>(), Arg.Any<ProxyCheckRequestOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<IpResult?>(lookup.Task));
        firstCache.ClearReceivedCalls();
        var secondCache = Substitute.For<IProxyCheckCacheProvider>();

        const string json = """
            {
                "status": "ok",
                "8.8.8.8": { "detections": { "proxy": true } },
                "1.1.1.1": { "detections": { "proxy": false } },
                "test@example.com": { "detections": { "disposable": true } }
            }
            """;
        var handler = new RecordingHandler(() => json);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: firstCache) { DayLimit = 1 };

        // Act
        // The first lookup waits, so the second IP address and the email address are looked up after the change.
        var query = client.QueryAsync(["8.8.8.8", "1.1.1.1", "test@example.com"],
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(query.IsCompleted);
        client.DayLimit = 2;
        client.CacheProvider = secondCache;
        lookup.SetResult(null);
        await query;

        // Assert
        var calls = firstCache.ReceivedCalls().ToList();
        Assert.Equal(
            ["GetAsync", "GetAsync", "GetAsync", "SetAsync", "SetAsync", "SetAsync"],
            calls.Select(call => call.GetMethodInfo().Name));
        Assert.Equal(2, calls.Count(call => call.GetArguments()[0] is "test@example.com"));
        Assert.All(calls, call => Assert.Equal(new ProxyCheckRequestOptions { DayLimit = 1 }, call.GetArguments()[1]));
        Assert.Empty(secondCache.ReceivedCalls());
    }

    [Fact]
    public async Task DayLimitSeparatesCacheEntries()
    {
        // Arrange
        const string json = """
            {
                "status": "ok",
                "8.8.8.8": { "detections": { "proxy": true } },
                "test@example.com": { "detections": { "disposable": true } }
            }
            """;
        var handler = new RecordingHandler(() => json);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());

        // Act
        foreach (var days in new double?[] { 0.5, 7, 7, null, null })
        {
            client.DayLimit = days;
            await client.QueryAsync(["8.8.8.8", "test@example.com"],
                cancellationToken: TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal(
            [
                "https://proxycheck.io/v3/?ver=24-June-2026&days=0.5",
                "https://proxycheck.io/v3/?ver=24-June-2026&days=7",
                "https://proxycheck.io/v3/?ver=24-June-2026"
            ],
            handler.Requests.Select(r => r.Url));
        Assert.All(handler.Requests, r => Assert.Equal("ips=8.8.8.8,test@example.com", r.Body));
    }
}
