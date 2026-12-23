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
        var result = await RunReadmeExample(httpClientFactory);

        // Assert
        Assert.Equal(StatusResult.OK, result.Status);
        Assert.True(result.Results[IPAddress.Parse("104.16.255.200")].Detections?.Proxy);
    }

    [Fact]
    public async Task EmailExampleFindsTheDisposableAddress()
    {
        // Arrange
        var handler = new RecordingHandler(() => RecordedAnswers.Read("ipv6-and-email.json"));

        // Act
        var isDisposable = await RunEmailExample(new ProxyCheckClient(handler.CreateFactory()));

        // Assert
        Assert.True(isDisposable);
        Assert.Equal("ips=test@example.com", Assert.Single(handler.Requests).Body);
    }

    [Theory]
    [InlineData("batch-hosting-vpn-clean.json", HttpStatusCode.OK, "185.59.221.75", "block")]
    [InlineData("batch-hosting-vpn-clean.json", HttpStatusCode.OK, "98.75.2.4", "allow")]
    [InlineData("batch-with-invalid-address.json", HttpStatusCode.OK, "127.0.0.1",
        "not checked: Invalid or Internal IP Address.")]
    [InlineData("error-no-valid-address.http400.json", HttpStatusCode.BadRequest, "127.0.0.1",
        "not checked: proxycheck.io reported an error (HTTP 400): No valid IP Addresses supplied.")]
    public async Task ErrorExampleTellsNotCheckedFromClean(string file, HttpStatusCode code, string address,
        string expected)
    {
        var handler = new RecordingHandler(() => RecordedAnswers.Read(file), code);

        Assert.Equal(expected, await RunErrorExample(new ProxyCheckClient(handler.CreateFactory()), IPAddress.Parse(address)));
    }

    [Fact]
    public async Task CacheExampleSendsOneRequest()
    {
        // Arrange
        var handler = new RecordingHandler(() => RecordedAnswers.Read("address-forms.json"));

        // Act
        var (first, second) = await RunCacheExample(handler.CreateFactory());

        // Assert
        Assert.Single(handler.Requests);
        Assert.Same(first.Results.Values.Single(), second.Results.Values.Single());
    }

    [Theory]
    [InlineData("batch-hosting-vpn-clean.json", "185.59.221.75", false, true)]
    [InlineData("batch-hosting-vpn-clean.json", "1.10.176.179", false, false)]
    [InlineData("batch-with-invalid-address.json", "127.0.0.1", true, false)]
    public async Task MigrationExampleReportsProxiesAndVpns(string file, string address, bool notChecked, bool blocked)
    {
        var handler = new RecordingHandler(() => RecordedAnswers.Read(file));

        Assert.Equal((notChecked, blocked), await RunMigrationExample(handler.CreateFactory(), IPAddress.Parse(address)));
    }

    // The only recorded VPN is a proxy too. Without the changed value, an example that reads only Proxy would pass.
    [Fact]
    public async Task ExamplesReportAVpnThatIsNoProxy()
    {
        var json = RecordedAnswers.Read("batch-hosting-vpn-clean.json").Replace("\"proxy\": true", "\"proxy\": false");
        var handler = new RecordingHandler(() => json);
        var ip = IPAddress.Parse("185.59.221.75");

        Assert.Equal("block", await RunErrorExample(new ProxyCheckClient(handler.CreateFactory()), ip));
        Assert.Equal((false, true), await RunMigrationExample(handler.CreateFactory(), ip));
    }

    // The API can leave out a single value, and then nothing says that the address is clean.
    [Fact]
    public async Task ExamplesDoNotTreatAMissingValueAsClean()
    {
        var json = RecordedAnswers.Read("batch-hosting-vpn-clean.json").Replace("\"anonymous\"", "\"other\"");
        var handler = new RecordingHandler(() => json);
        var ip = IPAddress.Parse("98.75.2.4");

        Assert.Equal("not checked: ", await RunErrorExample(new ProxyCheckClient(handler.CreateFactory()), ip));
        Assert.Equal((true, false), await RunMigrationExample(handler.CreateFactory(), ip));
    }

    // The examples have no token, because they stay equal to the README.
    private static async Task<ProxyCheckResult> RunReadmeExample(IHttpClientFactory httpClientFactory)
    {
        // README example: begin
        var client = new ProxyCheckClient(httpClientFactory, "your-api-key");

        var result = await client.QueryAsync("104.16.255.200");
        // README example: end

        return result;
    }

    private static async Task<bool> RunEmailExample(ProxyCheckClient client)
    {
        // README example email: begin
        var result = await client.QueryAsync("test@example.com");

        var isDisposable = result.EmailResults["test@example.com"].IsDisposable == true;
        // README example email: end

        return isDisposable;
    }

    private static async Task<string> RunErrorExample(ProxyCheckClient client, IPAddress ip)
    {
        // README example errors: begin
        string decision;
        try
        {
            var result = await client.QueryAsync(ip);
            var entry = result.Results[ip];

            decision = entry.Detections?.Anonymous switch
            {
                true => "block",
                false => "allow",
                null => $"not checked: {entry.Error}"
            };
        }
        catch (ProxyCheckException e)
        {
            decision = $"not checked: {e.Message}";
        }
        // README example errors: end

        return decision;
    }

    private static async Task<(ProxyCheckResult First, ProxyCheckResult Second)> RunCacheExample(
        IHttpClientFactory httpClientFactory)
    {
        // README example cache: begin
        var cache = new SimpleInMemoryCache(TimeSpan.FromMinutes(10));
        var client = new ProxyCheckClient(httpClientFactory, "your-api-key", cache);

        var first = await client.QueryAsync("8.8.8.8");
        var second = await client.QueryAsync("8.8.8.8"); // from the cache, without a request
        // README example cache: end

        return (first, second);
    }

    private static async Task<(bool NotChecked, bool Blocked)> RunMigrationExample(IHttpClientFactory httpClientFactory,
        IPAddress ip)
    {
        // README example migration: begin
        // 3.0.0
        var client = new ProxyCheckClient(httpClientFactory, "your-api-key");
        var result = await client.QueryAsync(ip);

        var anonymous = result.Results[ip].Detections?.Anonymous;
        var notChecked = anonymous == null;
        var blocked = anonymous == true;
        // README example migration: end

        return (notChecked, blocked);
    }
}
