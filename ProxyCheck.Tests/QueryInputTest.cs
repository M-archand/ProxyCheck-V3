using System.Net;
using NSubstitute;

namespace ProxyCheck.Tests;

public class QueryInputTest
{
    [Fact]
    public async Task MoreThan1000DifferentAddressesAreRejectedBeforeAnyCall()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var cache = Substitute.For<IProxyCheckCacheProvider>();
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);
        string[] addresses = [.. CreateIps(600), .. CreateEmails(401)];

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => client.QueryAsync(addresses));

        // Assert
        Assert.Equal("addresses", exception.ParamName);
        Assert.Empty(cache.ReceivedCalls());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task DuplicatesCountOnceAndAreSentOnce()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory());
        var ips = CreateIps(600);
        var emails = CreateEmails(400);
        string[] addresses = [.. ips, .. ips, $"::ffff:{ips[0]}", .. emails, emails[0]];

        // Act
        await client.QueryAsync(addresses);

        // Assert
        var body = Assert.Single(handler.Requests).Body;
        Assert.StartsWith("ips=", body);
        var sent = body["ips=".Length..].Split(',');
        Assert.Equal(1000, sent.Length);
        Assert.Equal(ips.Concat(emails).ToHashSet(), sent.ToHashSet());
    }

    [Fact]
    public async Task MappedAndPlainFormAreOneLookup()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok", "8.8.8.8": { "detections": { "proxy": true } } }""");
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());
        var mapped = IPAddress.Parse("::ffff:8.8.8.8");
        var plain = IPAddress.Parse("8.8.8.8");

        // Act
        var first = await client.QueryAsync(mapped);
        var second = await client.QueryAsync([mapped, plain]);

        // Assert
        Assert.Equal("ips=8.8.8.8", Assert.Single(handler.Requests).Body);

        var entry = Assert.Single(first.Results);
        Assert.Equal(mapped, entry.Key);
        Assert.True(entry.Value.Detections?.Proxy);

        Assert.Equal(2, second.Results.Count);
        Assert.Same(second.Results[plain], second.Results[mapped]);
        Assert.True(second.Results[plain].Detections?.Proxy);
    }

    [Fact]
    public async Task ScopeIdIsNotSent()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok", "fe80::1": { "detections": { "proxy": true } } }""");
        var client = new ProxyCheckClient(handler.CreateFactory());
        var ip = IPAddress.Parse("fe80::1%3");

        // Act
        var result = await client.QueryAsync(ip);

        // Assert
        Assert.Equal("ips=fe80::1", Assert.Single(handler.Requests).Body);
        var entry = Assert.Single(result.Results);
        Assert.Equal(ip, entry.Key);
        Assert.Equal(3, entry.Key.ScopeId);
        Assert.True(entry.Value.Detections?.Proxy);
    }

    [Theory]
    [InlineData("@b")]
    [InlineData("a@")]
    [InlineData("a@b@c")]
    [InlineData("a@b,c")]
    [InlineData("a @b")]
    [InlineData("a@b\n")]
    [InlineData("a@b\0")]
    [InlineData("example.com")]
    public async Task InvalidTextIsRejectedBeforeAnyCall(string text)
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var cache = Substitute.For<IProxyCheckCacheProvider>();
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);

        // Act
        var alone = await Assert.ThrowsAsync<ArgumentException>(() => client.QueryAsync(text));
        var inArray = await Assert.ThrowsAsync<ArgumentException>(() => client.QueryAsync(["8.8.8.8", text]));

        // Assert
        Assert.Equal("address", alone.ParamName);
        Assert.Equal("addresses", inArray.ParamName);
        Assert.Empty(cache.ReceivedCalls());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task EmailAddressWithoutTopLevelDomainIsAccepted()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        await client.QueryAsync("user@localhost");

        // Assert
        Assert.Equal("ips=user@localhost", Assert.Single(handler.Requests).Body);
    }

    private static string[] CreateIps(int count)
        => Enumerable.Range(0, count).Select(i => $"10.0.{i / 256}.{i % 256}").ToArray();

    private static string[] CreateEmails(int count)
        => Enumerable.Range(0, count).Select(i => $"user{i}@example.com").ToArray();
}
