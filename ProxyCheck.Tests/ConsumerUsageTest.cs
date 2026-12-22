using System.Net;
using NSubstitute;
using ProxyCheck;
using ProxyCheck.Tests;

// Outside the ProxyCheck namespace on purpose, like the code of a package consumer. Inside ProxyCheck.* a clash
// between the namespace and a type name stays hidden, because names resolve through the enclosing namespace first.
namespace ConsumerApp;

public class ConsumerUsageTest
{
    [Fact]
    public async Task ReadmeExampleWorksOutsideTheLibraryNamespace()
    {
        // Arrange
        var handler = Substitute.For<HttpMessageHandler>();
        handler
            .SetupRequest(HttpMethod.Post, "https://proxycheck.io/v3/?key=your-api-key&ver=24-June-2026")
            .ReturnsResponse(HttpStatusCode.OK, """{ "status": "ok", "104.16.255.200": { "detections": { "proxy": true } } }""");

        using var httpClient = new HttpClient(handler);

        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient().Returns(httpClient);

        // Act
        // README example: begin
        var client = new ProxyCheckClient(httpClientFactory, "your-api-key");

        var result = await client.QueryAsync("104.16.255.200");
        // README example: end

        // Assert
        Assert.Equal(StatusResult.OK, result.Status);
        Assert.True(result.Results[IPAddress.Parse("104.16.255.200")].Detections?.Proxy);
    }
}
