using System.Net;
using System.Reflection;
using NSubstitute;

namespace ProxyCheck.Tests;

public class SimpleInMemoryCacheTest
{
    [Fact]
    public async Task ConcurrentReadsAndWritesKeepTheCacheUsable()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache();
        var options = new ProxyCheckRequestOptions();
        const int writers = 4;
        const int writesPerWriter = 500;

        // Act
        var tasks = Enumerable.Range(0, writers).Select(writer => Task.Run(async () =>
        {
            for (var i = 0; i < writesPerWriter; i++)
            {
                var ip = CreateIp(writer, i);
                await cache.SetAsync(ip, options, IpResult.FromJson("{}"), cancellationToken);
                await cache.GetAsync(ip, options, cancellationToken);
            }
        }));
        await Task.WhenAll(tasks);

        // Assert
        for (var writer = 0; writer < writers; writer++)
        {
            for (var i = 0; i < writesPerWriter; i++)
            {
                Assert.NotNull(await cache.GetAsync(CreateIp(writer, i), options, cancellationToken));
            }
        }
    }

    [Fact]
    public async Task ExpiredRecordsAreNotReturned()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache(TimeSpan.Zero);
        var options = new ProxyCheckRequestOptions();
        var ip = IPAddress.Parse("10.0.0.1");

        // Act
        await cache.SetAsync(ip, options, IpResult.FromJson("{}"), cancellationToken);

        // Assert
        Assert.Null(await cache.GetAsync(ip, options, cancellationToken));
    }

    [Fact]
    public async Task RecordsWithTheLongestAgeAreReturned()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache(TimeSpan.MaxValue);
        var options = new ProxyCheckRequestOptions();
        var ip = IPAddress.Parse("10.0.0.1");

        // Act
        await cache.SetAsync(ip, options, IpResult.FromJson("{}"), cancellationToken);

        // Assert
        Assert.NotNull(await cache.GetAsync(ip, options, cancellationToken));
    }

    [Fact]
    public void NegativeAgeIsRejected()
    {
        // Act
        // This value is -1 ms and means "no limit" elsewhere in .NET. Here it must not turn the cache off.
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new SimpleInMemoryCache(Timeout.InfiniteTimeSpan));

        // Assert
        Assert.Equal("maxCacheAge", exception.ParamName);
    }

    [Theory]
    [InlineData(60, false, 90, true)]
    [InlineData(60, false, 0, false)]
    [InlineData(-60, true, 90, true)]
    [InlineData(-60, true, 0, false)]
    [InlineData(-60, false, 90, false)]
    [InlineData(-60, null, 90, false)]
    public async Task DelistDateLimitsTheAge(int minutesUntilDate, bool? delisted, int maxAgeInMinutes, bool found)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache(TimeSpan.FromMinutes(maxAgeInMinutes));
        var options = new ProxyCheckRequestOptions();
        var ip = IPAddress.Parse("10.0.0.1");
        var result = CreateDetection(delisted, DateTimeOffset.UtcNow.AddMinutes(minutesUntilDate));

        // Act
        await cache.SetAsync(ip, options, result, cancellationToken);

        // Assert
        Assert.Equal(found ? result : null, await cache.GetAsync(ip, options, cancellationToken));
    }

    [Fact]
    public async Task ResultExpiresAtTheDelistDate()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache(TimeSpan.MaxValue);
        var options = new ProxyCheckRequestOptions();
        var ip = IPAddress.Parse("10.0.0.1");
        var delistAt = DateTimeOffset.UtcNow.AddSeconds(1);

        // Act
        await cache.SetAsync(ip, options, CreateDetection(false, delistAt), cancellationToken);
        var before = await cache.GetAsync(ip, options, cancellationToken);
        var dateHasPassed = DateTimeOffset.UtcNow >= delistAt;
        while (DateTimeOffset.UtcNow < delistAt)
            await Task.Delay(50, cancellationToken);

        // Assert
        // On a slow machine, the date can pass before the first read.
        Assert.True(before != null || dateHasPassed);
        Assert.Null(await cache.GetAsync(ip, options, cancellationToken));
    }

    [Fact]
    public async Task OutdatedDetectionReplacesAnOlderEntry()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache();
        var options = new ProxyCheckRequestOptions();
        var ip = IPAddress.Parse("10.0.0.1");
        await cache.SetAsync(ip, options, IpResult.FromJson("{}"), cancellationToken);

        // Act
        await cache.SetAsync(ip, options, CreateDetection(false, DateTimeOffset.UtcNow.AddMinutes(-1)), cancellationToken);

        // Assert
        Assert.Null(await cache.GetAsync(ip, options, cancellationToken));
    }

    [Fact]
    public async Task RecordsStayKeyedByTheOptionsTheyWereStoredWith()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var cache = new SimpleInMemoryCache();
        var ip = IPAddress.Parse("10.0.0.1");
        var stored = new ProxyCheckRequestOptions { DayLimit = 1 };

        // Act
        await cache.SetAsync(ip, stored, IpResult.FromJson("{}"), cancellationToken);

        // Assert
        Assert.Null(await cache.GetAsync(ip, new ProxyCheckRequestOptions { DayLimit = 2 }, cancellationToken));
        Assert.NotNull(await cache.GetAsync(ip, new ProxyCheckRequestOptions { DayLimit = 1 }, cancellationToken));
    }

    [Fact]
    public async Task RepeatedQueryIsAnsweredFromTheCache()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = Substitute.For<HttpMessageHandler>();
        handler
            .GetType()
            .GetMethod("SendAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(handler, [Arg.Any<HttpRequestMessage>(), Arg.Any<CancellationToken>()]);
        handler.ReturnsResponse(HttpStatusCode.OK, """{ "status": "ok", "104.16.255.200": { "detections": { "proxy": true } } }""");

        using var client = new HttpClient(handler);
        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient().Returns(client);
        var proxyCheck = new ProxyCheckClient(httpClientFactory, "test-api-key", new SimpleInMemoryCache());
        var ip = IPAddress.Parse("104.16.255.200");

        // Act
        await proxyCheck.QueryAsync(ip, cancellationToken: cancellationToken);
        var second = await proxyCheck.QueryAsync(ip, cancellationToken: cancellationToken);

        // Assert
        Assert.True(second.Results[ip].Detections?.Proxy);
        Assert.Single(handler.ReceivedCalls(), call => call.GetMethodInfo().Name == "SendAsync");
    }

    private static IpResult CreateDetection(bool? delisted, DateTimeOffset delistAt)
    {
        var flag = delisted switch
        {
            true => "true",
            false => "false",
            null => "null"
        };
        return IpResult.FromJson(
            $$"""{ "detection_history": { "delisted": {{flag}}, "delist_datetime": "{{delistAt:O}}" } }""");
    }

    private static IPAddress CreateIp(int writer, int i)
        => new(new byte[] { 10, (byte)writer, (byte)(i >> 8), (byte)i });
}
