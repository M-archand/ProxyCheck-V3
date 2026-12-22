namespace ProxyCheck.Tests;

public class EmailResultTest
{
    [Fact]
    public void DisposableAndReusableAddressesDiffer()
    {
        var disposable = EmailResult.FromJson(RecordedAnswers.ReadEntry("ipv6-and-email.json", "test@example.com"));
        var reusable = EmailResult.FromJson(RecordedAnswers.ReadEntry("batch-with-reusable-email.json", "test@gmail.com"));

        Assert.True(disposable.IsDisposable);
        Assert.NotNull(reusable.IsDisposable);
        Assert.False(reusable.IsDisposable);
    }

    [Fact]
    public void RejectedAddressHasNoDetections()
    {
        var result = EmailResult.FromJson(RecordedAnswers.ReadEntry("address-forms.json", "notanaddress"));

        Assert.Equal("Invalid or Internal IP Address.", result.Error);
        Assert.Null(result.Detections);
        Assert.Null(result.IsDisposable);
    }

    [Theory]
    [InlineData("\"x\"", "x")]
    [InlineData("""{ "code": 5 }""", """{ "code": 5 }""")]
    public void EntryWithAnErrorHasNoDetections(string error, string expected)
    {
        // Arrange
        var json = $$"""{ "error": {{error}}, "detections": { "disposable": false } }""";

        // Act
        var result = EmailResult.FromJson(json);

        // Assert
        Assert.Equal(expected, result.Error);
        Assert.Null(result.Detections);
        Assert.Null(result.IsDisposable);
        Assert.Equal("detections", Assert.Single(result.UnknownValues.Keys));
        Assert.Equal(json, result.ToJson());
    }

    [Fact]
    public void UnexpectedValuesStayReadable()
    {
        // Arrange
        const string json = """{ "detections": { "disposable": "yes", "catch_all": true }, "domain": "example.com" }""";

        // Act
        var result = EmailResult.FromJson(json);

        // Assert
        Assert.NotNull(result.Detections);
        Assert.Null(result.Detections.Disposable);
        Assert.Null(result.IsDisposable);
        Assert.Equal(["catch_all", "disposable"], result.Detections.UnknownValues.Keys.Order());
        Assert.Equal("yes", result.Detections.UnknownValues["disposable"].GetString());
        Assert.True(result.Detections.UnknownValues["catch_all"].GetBoolean());
        Assert.Equal("domain", Assert.Single(result.UnknownValues.Keys));
        Assert.Equal("example.com", result.UnknownValues["domain"].GetString());
        Assert.Equal(json, result.ToJson());
    }
}
