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
            .SetupRequest(HttpMethod.Post, "https://proxycheck.io/v2/?key=your-api-key&vpn=0&asn=0&node=0&time=0&inf=1&port=0&seen=0&days=7&risk=0")
            .ReturnsResponse(HttpStatusCode.OK, """{ "status": "ok", "104.16.255.200": { "proxy": "yes" } }""");

        using var httpClient = new HttpClient(handler);

        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient().Returns(httpClient);

        // Act
        // README example: begin
        var client = new ProxyCheckClient(httpClientFactory, "your-api-key")
        {
            UseTLS = true
        };

        var result = await client.QueryAsync("104.16.255.200");
        // README example: end

        // Assert
        Assert.Equal(StatusResult.OK, result.Status);
        Assert.True(result.Results[IPAddress.Parse("104.16.255.200")].IsProxy);
    }
}
