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
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => client.QueryAsync(addresses, cancellationToken: TestContext.Current.CancellationToken));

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
        await client.QueryAsync(addresses, cancellationToken: TestContext.Current.CancellationToken);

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
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => """{ "status": "ok", "8.8.8.8": { "detections": { "proxy": true } } }""");
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());
        var mapped = IPAddress.Parse("::ffff:8.8.8.8");
        var plain = IPAddress.Parse("8.8.8.8");

        // Act
        var first = await client.QueryAsync(mapped, cancellationToken: cancellationToken);
        var second = await client.QueryAsync([mapped, plain], cancellationToken: cancellationToken);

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
        var result = await client.QueryAsync(ip, cancellationToken: TestContext.Current.CancellationToken);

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
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1.2")]
    [InlineData("0x7f000001")]
    [InlineData("010.0.0.1")]
    [InlineData("8.8.8.010")]
    [InlineData("08.8.8.8")]
    [InlineData("8.8.8.8:80")]
    [InlineData(" 8.8.8.8")]
    [InlineData("8.8.8.8 ")]
    [InlineData("[::1]")]
    [InlineData("[::1]:80")]
    [InlineData("2001:db8::1/64")]
    [InlineData("::ffff:010.0.0.1")]
    [InlineData("::ffff:8.8.8.010")]
    [InlineData("fe80::1%3,1.1.1.1")]
    [InlineData("fe80::1%3 ")]
    [InlineData("fe80::1%3 1.1.1.1")]
    [InlineData("fe80::1%3;1.1.1.1")]
    [InlineData("fe80::1%3|1.1.1.1")]
    [InlineData("fe80::1%3\0")]
    public async Task InvalidTextIsRejectedBeforeAnyCall(string text)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var cache = Substitute.For<IProxyCheckCacheProvider>();
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);

        // Act
        var alone = await Assert.ThrowsAsync<ArgumentException>(
            () => client.QueryAsync(text, cancellationToken: cancellationToken));
        var inArray = await Assert.ThrowsAsync<ArgumentException>(
            () => client.QueryAsync(["8.8.8.8", text], cancellationToken: cancellationToken));

        // Assert
        Assert.Equal("address", alone.ParamName);
        Assert.Equal("addresses", inArray.ParamName);
        Assert.Empty(cache.ReceivedCalls());
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("fe80::1%3", "fe80::1")]
    [InlineData("fe80::1%nope", "fe80::1")]
    [InlineData("fe80::1%", "fe80::1")]
    [InlineData("fe80::1%eth0.100", "fe80::1")]
    [InlineData("2001:DB8::1", "2001:db8::1")]
    [InlineData("2001:4860:4860:0::8888", "2001:4860:4860::8888")]
    [InlineData("::1.2.3.4", "::1.2.3.4")]
    [InlineData("::ffff:8.8.8.8", "8.8.8.8")]
    public async Task OtherFormsOfAnIpv6AddressAreAccepted(string text, string sent)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        await client.QueryAsync(text, cancellationToken: cancellationToken);
        await client.QueryAsync([text], cancellationToken: cancellationToken);

        // Assert
        Assert.Equal([$"ips={sent}", $"ips={sent}"], handler.Requests.Select(r => r.Body));
    }

    [Fact]
    public async Task AddressObjectIsAlwaysAccepted()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory());
        var ip = IPAddress.Parse("1");

        // Act
        await client.QueryAsync(ip, cancellationToken: cancellationToken);
        await client.QueryAsync([ip], cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(["ips=0.0.0.1", "ips=0.0.0.1"], handler.Requests.Select(r => r.Body));
    }

    [Fact]
    public async Task NullAndEmptyInputIsRejectedBeforeAnyCall()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var cache = Substitute.For<IProxyCheckCacheProvider>();
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: cache);
        var ip = IPAddress.Parse("8.8.8.8");

        // Act
        var nullArguments = new[]
        {
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => client.QueryAsync((string)null!, cancellationToken: cancellationToken)),
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => client.QueryAsync((IPAddress)null!, cancellationToken: cancellationToken)),
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => client.QueryAsync((string[])null!, cancellationToken: cancellationToken)),
            await Assert.ThrowsAsync<ArgumentNullException>(
                () => client.QueryAsync((IPAddress[])null!, cancellationToken: cancellationToken))
        };
        var invalidArrays = new[]
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => client.QueryAsync(["8.8.8.8", null!], cancellationToken: cancellationToken)),
            await Assert.ThrowsAsync<ArgumentException>(
                () => client.QueryAsync(Array.Empty<string>(), cancellationToken: cancellationToken)),
            await Assert.ThrowsAsync<ArgumentException>(
                () => client.QueryAsync([ip, null!], cancellationToken: cancellationToken)),
            await Assert.ThrowsAsync<ArgumentException>(
                () => client.QueryAsync(Array.Empty<IPAddress>(), cancellationToken: cancellationToken))
        };

        // Assert
        Assert.Equal(["address", "ipAddress", "addresses", "ipAddresses"], nullArguments.Select(e => e.ParamName));
        Assert.Equal(["addresses", "addresses", "ipAddresses", "ipAddresses"], invalidArrays.Select(e => e.ParamName));
        Assert.Empty(cache.ReceivedCalls());
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task InvalidInputIsReportedEvenWhenTheTokenIsCancelled()
    {
        // Arrange
        var client = new ProxyCheckClient(new RecordingHandler(() => """{ "status": "ok" }""").CreateFactory());
        var cancelled = new CancellationToken(canceled: true);

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => client.QueryAsync("1", cancellationToken: cancelled));

        // Assert
        Assert.Equal("address", exception.ParamName);
    }

    [Fact]
    public void NullClientFactoryIsRejected()
    {
        // Act
        var exception = Assert.Throws<ArgumentNullException>(() => new ProxyCheckClient(null!));

        // Assert
        Assert.Equal("clientFactory", exception.ParamName);
    }

    [Fact]
    public async Task EmailAddressWithoutTopLevelDomainIsAccepted()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        await client.QueryAsync("user@localhost", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("ips=user@localhost", Assert.Single(handler.Requests).Body);
    }

    private static string[] CreateIps(int count)
        => Enumerable.Range(0, count).Select(i => $"10.0.{i / 256}.{i % 256}").ToArray();

    private static string[] CreateEmails(int count)
        => Enumerable.Range(0, count).Select(i => $"user{i}@example.com").ToArray();
}
