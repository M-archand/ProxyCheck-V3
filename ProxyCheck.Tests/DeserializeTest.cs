using System.Net;
using NSubstitute;

namespace ProxyCheck.Tests;

public class DeserializeTest
{
    [Fact]
    public async Task RecordedAnswerIsReadIntoTypedProperties()
    {
        // Arrange
        var handler = Substitute.For<HttpMessageHandler>();
        handler
            .SetupRequest(HttpMethod.Post, "https://proxycheck.io/v3/?ver=24-June-2026&node=1")
            .ReturnsResponse(HttpStatusCode.OK, RecordedAnswers.Read("batch-hosting-vpn-clean.json"));

        using var client = new HttpClient(handler);

        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient().Returns(client);

        var proxyCheck = new ProxyCheckClient(httpClientFactory) { IncludeNode = true };

        // Act
        var result = await proxyCheck.QueryAsync(["98.75.2.4", "185.59.221.75", "1.10.176.179"],
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(StatusResult.OK, result.Status);
        Assert.Null(result.Message);
        Assert.Equal("FERMI", result.Node);
        Assert.Equal("24-June-2026", result.ApiVersion);
        Assert.Equal(TimeSpan.FromMilliseconds(9), result.QueryTime);
        Assert.Equal(3, result.Results.Count);
        Assert.Empty(result.EmailResults);
        Assert.Empty(result.UnknownValues);

        Assert.Equal(33, result.Results[IPAddress.Parse("98.75.2.4")].Detections?.Risk);
        Assert.Equal("IVPN", result.Results[IPAddress.Parse("185.59.221.75")].Operator?.Name);
        Assert.False(result.Results[IPAddress.Parse("1.10.176.179")].Detections?.Anonymous);
    }

    [Fact]
    public async Task UnknownKeysStayReadable()
    {
        const string json =
            """
            {
                "status": "ok",
                "foo": "bar"
            }
            """;

        // Arrange
        var handler = Substitute.For<HttpMessageHandler>();
        handler
            .SetupRequest(HttpMethod.Post, "https://proxycheck.io/v3/?ver=24-June-2026")
            .ReturnsResponse(HttpStatusCode.OK, json);

        using var client = new HttpClient(handler);

        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient().Returns(client);

        var proxyCheck = new ProxyCheckClient(httpClientFactory);

        // Act
        var result = await proxyCheck.QueryAsync("104.16.255.200",
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var unknown = Assert.Single(result.UnknownValues);
        Assert.Equal("foo", unknown.Key);
        Assert.Equal("bar", unknown.Value.GetString());
    }
}
