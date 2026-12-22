using System.Globalization;
using System.Net;
using System.Reflection;
using NSubstitute;

namespace ProxyCheck.Tests;

public class RequestUriTest
{
    [Fact]
    public async Task ApiKeyIsSentInQueryString()
    {
        // Arrange
        var handler = Substitute.For<HttpMessageHandler>();
        handler
            .GetType()
            .GetMethod("SendAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(handler, [Arg.Any<HttpRequestMessage>(), Arg.Any<CancellationToken>()]);
        handler.ReturnsResponse(HttpStatusCode.OK, """{ "status": "ok" }""");

        using var client = new HttpClient(handler);

        var httpClientFactory = Substitute.For<IHttpClientFactory>();
        httpClientFactory.CreateClient().Returns(client);

        var proxyCheck = new ProxyCheckClient(httpClientFactory, "test-api-key");

        // Act
        await proxyCheck.QueryAsync("104.16.255.200", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var request = handler.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == "SendAsync")
            .Select(call => call.GetOriginalArguments().First())
            .Cast<HttpRequestMessage>()
            .Single();

        var uri = request.RequestUri!;
        Assert.Equal("/v3/", uri.AbsolutePath);
        Assert.DoesNotContain("key=", uri.AbsolutePath);
        Assert.Contains("key=test-api-key", uri.Query);
        Assert.Equal(
            "https://proxycheck.io/v3/?key=test-api-key&ver=24-June-2026",
            uri.ToString());
    }

    [Fact]
    public async Task DefaultQuerySendsOnlyTheApiVersion()
    {
        // Arrange
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory());

        // Act
        await client.QueryAsync("8.8.8.8", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var request = Assert.Single(handler.Requests);
        Assert.Equal("https://proxycheck.io/v3/?ver=24-June-2026", request.Url);
        Assert.Equal("ips=8.8.8.8", request.Body);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("ar-SA")]
    public async Task DayLimitIsSentInTheSameFormInEveryCulture(string culture)
    {
        // Arrange
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        var handler = new RecordingHandler(() => """{ "status": "ok" }""");
        var client = new ProxyCheckClient(handler.CreateFactory()) { DayLimit = 0.5 };

        // Act
        await client.QueryAsync("8.8.8.8", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.EndsWith("&days=0.5", Assert.Single(handler.Requests).Url);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.009)]
    [InlineData(60.01)]
    [InlineData(double.NaN)]
    public void DayLimitOutsideTheRangeIsRejected(double days)
    {
        // Arrange
        var client = new ProxyCheckClient(Substitute.For<IHttpClientFactory>()) { DayLimit = 7 };

        // Act
        var fromClient = Assert.Throws<ArgumentOutOfRangeException>(() => client.DayLimit = days);
        var fromOptions = Assert.Throws<ArgumentOutOfRangeException>(
            () => new ProxyCheckRequestOptions { DayLimit = days });

        // Assert
        Assert.Equal("DayLimit", fromClient.ParamName);
        Assert.Equal("DayLimit", fromOptions.ParamName);
        Assert.Equal(7, client.DayLimit);

        // Both ends of the range are valid.
        client.DayLimit = 0.01;
        Assert.Equal(0.01, client.DayLimit);
        client.DayLimit = 60;
        Assert.Equal(60, client.DayLimit);
    }
}
