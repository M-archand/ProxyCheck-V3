using System.Net;
using System.Reflection;

namespace ProxyCheck.Tests;

public class PublicApiTest
{
    // Every other public class is a result. A new one is checked without a change here, except for the count.
    private static readonly Type[] OtherClasses =
    [
        typeof(ProxyCheckClient),
        typeof(SimpleInMemoryCache),
        typeof(ProxyCheckRequestOptions),
        typeof(ProxyCheckException),
        typeof(NetworkTypes)
    ];

    [Fact]
    public void ResultTypesHaveNoPublicConstructorAndNoSetter()
    {
        // Act
        var resultTypes = typeof(ProxyCheckClient).Assembly.GetExportedTypes()
            .Where(type => type.IsClass)
            .Except(OtherClasses)
            .ToArray();

        // Assert
        Assert.Equal(12, resultTypes.Length);
        Assert.All(resultTypes, type =>
        {
            Assert.Empty(type.GetConstructors());

            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            Assert.NotEmpty(properties);
            Assert.DoesNotContain(properties, property => property.CanWrite);
        });
    }

    [Fact]
    public async Task CollectionsOfAResultCannotBeChanged()
    {
        // Arrange
        var handler = new RecordingHandler(() => RecordedAnswers.Read("batch-hosting-vpn-clean.json"));
        var client = new ProxyCheckClient(handler.CreateFactory());
        var ip = IPAddress.Parse("185.59.221.75");

        // Act
        var result = await client.QueryAsync(ip, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var results = Assert.IsAssignableFrom<IDictionary<IPAddress, IpResult>>(result.Results);
        var emailResults = Assert.IsAssignableFrom<IDictionary<string, EmailResult>>(result.EmailResults);
        var protocols = Assert.IsAssignableFrom<IList<string>>(result.Results[ip].Operator?.Protocols);
        Assert.Throws<NotSupportedException>(results.Clear);
        Assert.Throws<NotSupportedException>(emailResults.Clear);
        Assert.Throws<NotSupportedException>(protocols.Clear);
        Assert.Single(result.Results);
        Assert.Equal(4, protocols.Count);
    }
}
