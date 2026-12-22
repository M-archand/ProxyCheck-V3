using System.Net;

namespace ProxyCheck.Tests;

public class MissingAnswerTest
{
    [Fact]
    public async Task AddressWithoutAnswerGetsAnError()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        const string json = """{ "status": "warning", "message": "Low on queries", "8.8.8.8": "unexpected", "8.8.4.4": null }""";
        var handler = new RecordingHandler(() => json);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());

        // Act
        var result = await client.QueryAsync(["8.8.8.8", "8.8.4.4", "1.1.1.1", "test@example.com"],
            cancellationToken: cancellationToken);
        await client.QueryAsync("1.1.1.1", cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(StatusResult.Warning, result.Status);
        Assert.Equal("Low on queries", result.Message);
        Assert.Equal(3, result.Results.Count);
        foreach (var text in new[] { "8.8.8.8", "8.8.4.4", "1.1.1.1" })
        {
            var entry = result.Results[IPAddress.Parse(text)];
            Assert.False(string.IsNullOrEmpty(entry.Error));
            Assert.Null(entry.Detections);
        }

        var email = Assert.Single(result.EmailResults);
        Assert.Equal("test@example.com", email.Key);
        Assert.False(string.IsNullOrEmpty(email.Value.Error));
        Assert.Null(email.Value.Detections);

        Assert.Equal("unexpected", result.UnknownValues["8.8.8.8"].GetString());

        Assert.Equal(["ips=8.8.8.8,8.8.4.4,1.1.1.1,test@example.com", "ips=1.1.1.1"], handler.Requests.Select(r => r.Body));
    }

    [Fact]
    public async Task KeyThatLooksLikeANumberIsNoAddress()
    {
        // Arrange
        var handler = new RecordingHandler(
            () => """{ "status": "ok", "1": { "detections": {} }, "8.8.8.8": { "detections": { "proxy": false } } }""");
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var result = await client.QueryAsync("8.8.8.8", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(IPAddress.Parse("8.8.8.8"), Assert.Single(result.Results).Key);
        Assert.Equal("1", Assert.Single(result.UnknownValues).Key);
    }

    [Fact]
    public async Task EntriesWithoutDetectionsAreNotCached()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var handler = new RecordingHandler(() => """{ "status": "ok", "8.8.8.8": {}, "test@example.com": {} }""");
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());

        // Act
        await client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: cancellationToken);
        await client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(["ips=8.8.8.8,test@example.com", "ips=8.8.8.8,test@example.com"], handler.Requests.Select(r => r.Body));
    }

    [Fact]
    public async Task EntriesWithAnErrorObjectAreNotCached()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        const string json = """
            {
                "status": "ok",
                "8.8.8.8": { "error": { "code": 5 }, "detections": { "proxy": false, "vpn": false } },
                "test@example.com": { "error": { "code": 5 }, "detections": { "disposable": false } }
            }
            """;
        var handler = new RecordingHandler(() => json);
        var client = new ProxyCheckClient(handler.CreateFactory(), cacheProvider: new SimpleInMemoryCache());

        // Act
        await client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: cancellationToken);
        await client.QueryAsync(["8.8.8.8", "test@example.com"], cancellationToken: cancellationToken);

        // Assert
        Assert.Equal(["ips=8.8.8.8,test@example.com", "ips=8.8.8.8,test@example.com"], handler.Requests.Select(r => r.Body));
    }

    [Fact]
    public async Task AnswerWithoutStatusThrows()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "8.8.8.8": { "detections": { "proxy": false } } }""");
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        var exception = await Assert.ThrowsAsync<ProxyCheckException>(
            () => client.QueryAsync("8.8.8.8", cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(exception.InnerException);
        Assert.Equal(HttpStatusCode.OK, exception.StatusCode);
    }
}
