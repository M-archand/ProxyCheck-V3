using System.Net;

namespace ProxyCheck.Tests;

public class RecordedAnswerTest
{
    // The library sends IPAddress.ToString(), and the API repeats the text that it received. The recordings were made
    // with longer forms of the same address, so the tests replace these keys with this one.
    private const string SentIpv6Text = "2001:4860:4860::8888";

    [Fact]
    public async Task IpAndEmailAddressesShareOneQuery()
    {
        // Arrange
        var json = RecordedAnswers.Read("address-forms.json").Replace("2001:4860:4860:0::8888", SentIpv6Text);
        var handler = new RecordingHandler(() => json);
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var result = await client.QueryAsync(["8.8.8.8", "Test+Tag@Example.com", "2001:4860:4860:0::8888"], "signup",
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.Equal("ips=8.8.8.8,2001:4860:4860::8888,Test+Tag@Example.com&tag=signup", request.Body);

        Assert.Equal(2, result.Results.Count);
        Assert.Equal(207, result.Results[IPAddress.Parse("8.8.8.8")].DeviceEstimate?.Subnet);
        Assert.Equal("CA", result.Results[IPAddress.Parse(SentIpv6Text)].Location?.CountryCode);

        var email = Assert.Single(result.EmailResults);
        Assert.Equal("Test+Tag@Example.com", email.Key);
        Assert.True(email.Value.IsDisposable);

        Assert.Equal(["::ffff:8.8.8.8", "notanaddress"], result.UnknownValues.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task RepeatedEmailQueryIsAnsweredFromTheCache()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => RecordedAnswers.Read("address-forms.json"));
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());

        // Act
        await client.QueryAsync("Test+Tag@Example.com", cancellationToken: cancellationToken);
        var second = await client.QueryAsync("Test+Tag@Example.com", cancellationToken: cancellationToken);
        var requestsForOneText = handler.Requests.Count;
        await client.QueryAsync("test+tag@example.com", cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(1, requestsForOneText);
        Assert.Equal(StatusResult.OK, second.Status);
        Assert.True(second.EmailResults["Test+Tag@Example.com"].IsDisposable);
        Assert.Null(second.Message);
        Assert.Null(second.Node);
        Assert.Null(second.ApiVersion);
        Assert.Null(second.QueryTime);

        // The case counts, so the lower-case text is another address.
        Assert.Equal(["ips=Test+Tag@Example.com", "ips=test+tag@example.com"], handler.Requests.Select(r => r.Body));
    }

    [Fact]
    public async Task Ipv6AddressIsFoundUnderTheAddressThatWasPassed()
    {
        // Arrange
        var json = RecordedAnswers.Read("ipv6-and-email.json").Replace("2001:4860:4860:0:0:0:0:8888", SentIpv6Text);
        var handler = new RecordingHandler(() => json);
        var client = new ProxyCheckClient(handler.CreateFactory());
        var ip = IPAddress.Parse("2001:4860:4860:0:0:0:0:8888");

        // Act
        var result = await client.QueryAsync(ip, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("CA", result.Results[ip].Location?.CountryCode);
        Assert.Equal("ips=2001:4860:4860::8888", Assert.Single(handler.Requests).Body);
    }

    [Fact]
    public async Task ReusableEmailIsNotDisposable()
    {
        // Arrange
        var handler = new RecordingHandler(() => RecordedAnswers.Read("batch-with-reusable-email.json"));
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var result = await client.QueryAsync(["5.6.27.1", "5.6.27.2", "test@gmail.com"],
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.EmailResults["test@gmail.com"].IsDisposable);
        Assert.NotNull(result.Results[IPAddress.Parse("5.6.27.1")].Detections);
        Assert.NotNull(result.Results[IPAddress.Parse("5.6.27.2")].Detections);

        // This recording has no "version".
        Assert.Null(result.ApiVersion);
    }

    [Fact]
    public async Task RejectedAddressHasOnlyAnErrorAndIsAskedAgain()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => RecordedAnswers.Read("batch-with-invalid-address.json"));
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());
        var rejected = IPAddress.Parse("127.0.0.1");
        var valid = IPAddress.Parse("8.8.8.8");

        // Act
        var first = await client.QueryAsync([rejected, valid], cancellationToken: cancellationToken);
        var second = await client.QueryAsync([rejected, valid], cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(["ips=127.0.0.1,8.8.8.8", "ips=127.0.0.1"], handler.Requests.Select(r => r.Body));
        foreach (var result in new[] { first, second })
        {
            Assert.Equal(2, result.Results.Count);
            Assert.False(result.Results[valid].Detections?.Anonymous);

            var entry = result.Results[rejected];
            Assert.Equal("Invalid or Internal IP Address.", entry.Error);
            Assert.Null(entry.Network);
            Assert.Null(entry.Location);
            Assert.Null(entry.DeviceEstimate);
            Assert.Null(entry.Detections);
            Assert.Null(entry.DetectionHistory);
            Assert.Null(entry.AttackHistory);
            Assert.Null(entry.Operator);
        }

        // One address was sent, so the answer of the API counts and not the cache.
        Assert.Equal("24-June-2026", second.ApiVersion);
    }

    [Fact]
    public async Task RefusedQueryThrows()
    {
        // Arrange
        var handler = new RecordingHandler(() => RecordedAnswers.Read("error-no-valid-address.http400.json"),
            HttpStatusCode.BadRequest);
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var exception = await Assert.ThrowsAsync<ProxyCheckException>(() => client.QueryAsync(
            ["127.0.0.1", "user@localhost"], cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(StatusResult.Error, exception.Status);
        Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
        Assert.Equal("No valid IP Addresses supplied.", exception.ApiMessage);
    }
}
