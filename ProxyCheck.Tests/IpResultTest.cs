using System.Reflection;
using System.Text.Json;

namespace ProxyCheck.Tests;

public class IpResultTest
{
    [Fact]
    public void HostingAddressHasEveryValue()
    {
        var result = IpResult.FromJson(RecordedAnswers.ReadEntry("batch-hosting-vpn-clean.json", "98.75.2.4"));

        Assert.Null(result.Error);
        Assert.Equal("AS16509", result.Network?.Asn);
        Assert.Equal("98.75.0.0/16", result.Network?.Range);
        Assert.Null(result.Network?.Hostname);
        Assert.Equal("Amazon.com, Inc.", result.Network?.Provider);
        Assert.Equal("Amazon.com, Inc.", result.Network?.Organisation);
        Assert.Equal(NetworkTypes.Hosting, result.Network?.Type);

        Assert.Equal("North America", result.Location?.ContinentName);
        Assert.Equal("NA", result.Location?.ContinentCode);
        Assert.Equal("United States", result.Location?.CountryName);
        Assert.Equal("US", result.Location?.CountryCode);
        Assert.Equal("Washington", result.Location?.RegionName);
        Assert.Equal("WA", result.Location?.RegionCode);
        Assert.Equal("Seattle", result.Location?.CityName);
        Assert.Equal("98108", result.Location?.PostalCode);
        Assert.Equal(47.4815, result.Location?.Latitude);
        Assert.Equal(-122.246, result.Location?.Longitude);
        Assert.Equal("America/Los_Angeles", result.Location?.TimeZone);
        Assert.Equal("Dollar", result.Location?.Currency?.Name);
        Assert.Equal("USD", result.Location?.Currency?.Code);
        Assert.Equal("$", result.Location?.Currency?.Symbol);

        Assert.Equal(1, result.DeviceEstimate?.Address);
        Assert.Equal(1, result.DeviceEstimate?.Subnet);

        Assert.True(result.Detections?.Hosting);
        Assert.False(result.Detections?.Proxy);
        Assert.Equal(33, result.Detections?.Risk);
        Assert.Equal(100, result.Detections?.Confidence);
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 18, 1, 45, TimeSpan.Zero), result.LastUpdated);
    }

    [Fact]
    public void VpnHasItsOperatorAndHistory()
    {
        var result = IpResult.FromJson(RecordedAnswers.ReadEntry("batch-hosting-vpn-clean.json", "185.59.221.75"));

        Assert.Equal("£", result.Location?.Currency?.Symbol);

        var detections = result.Detections;
        Assert.NotNull(detections);
        Assert.True(detections.Proxy);
        Assert.True(detections.Vpn);
        Assert.True(detections.Compromised);
        Assert.False(detections.Scraper);
        Assert.False(detections.Tor);
        Assert.True(detections.Hosting);
        Assert.True(detections.Anonymous);
        Assert.Equal(32590, detections.TimesSeen);
        Assert.Equal(new DateTimeOffset(2026, 6, 26, 22, 8, 47, TimeSpan.Zero), detections.FirstSeen);
        Assert.Equal(new DateTimeOffset(2026, 12, 22, 2, 58, 25, TimeSpan.Zero), detections.LastSeen);

        Assert.NotNull(result.DetectionHistory);
        Assert.False(result.DetectionHistory.Delisted);
        Assert.Equal(new DateTimeOffset(2026, 12, 22, 3, 49, 18, TimeSpan.Zero), result.DetectionHistory.DelistDateTime);

        var service = result.Operator;
        Assert.NotNull(service);
        Assert.Equal("IVPN", service.Name);
        Assert.Equal("https://www.ivpn.net/", service.Url);
        Assert.Equal("high", service.Anonymity);
        Assert.Equal("medium", service.Popularity);
        Assert.Equal(["datacenter_vpns"], service.Services);
        Assert.Equal(["WireGuard", "OpenVPN", "IPSec", "IKEv2"], service.Protocols);
        Assert.Equal(["Proxy-Seller"], service.AdditionalOperators);

        var policies = service.Policies;
        Assert.NotNull(policies);
        Assert.True(policies.AdFiltering);
        Assert.False(policies.FreeAccess);
        Assert.True(policies.PaidAccess);
        Assert.False(policies.PortForwarding);
        Assert.False(policies.Logging);
        Assert.True(policies.AnonymousPayments);
        Assert.True(policies.CryptoPayments);
        Assert.True(policies.TraceableOwnership);
    }

    [Fact]
    public void NullSectionsAreNull()
    {
        var result = IpResult.FromJson(RecordedAnswers.ReadEntry("batch-hosting-vpn-clean.json", "1.10.176.179"));

        Assert.Null(result.Error);
        Assert.Null(result.DetectionHistory);
        Assert.Null(result.AttackHistory);
        Assert.Null(result.Operator);
        Assert.NotNull(result.Location);
        Assert.Null(result.Location.PostalCode);
        Assert.Equal("1.10.176.179/28", result.Network?.Range);
    }

    // No recorded answer has an error together with other values, or an error that is not text.
    [Theory]
    [InlineData("\"x\"", "x")]
    [InlineData("""{ "code": 5 }""", """{ "code": 5 }""")]
    [InlineData("\"\\ud800\"", "\"\\ud800\"")]
    public void EntryWithAnErrorHasNoSections(string error, string expected)
    {
        // Arrange
        var json = $$"""
            {
                "error": {{error}},
                "network": { "asn": "AS15169" },
                "location": { "city_name": "Seattle" },
                "device_estimate": { "address": 1, "subnet": 1 },
                "detections": { "proxy": false, "vpn": false },
                "detection_history": { "delisted": false },
                "attack_history": { "login_attempt": 5 },
                "operator": { "name": "Example" },
                "last_updated": "2026-12-21T18:01:45Z"
            }
            """;

        // Act
        var result = IpResult.FromJson(json);

        // Assert
        Assert.Equal(expected, result.Error);
        Assert.Null(result.Network);
        Assert.Null(result.Location);
        Assert.Null(result.DeviceEstimate);
        Assert.Null(result.Detections);
        Assert.Null(result.DetectionHistory);
        Assert.Null(result.AttackHistory);
        Assert.Null(result.Operator);
        Assert.Null(result.LastUpdated);
        AssertUnknown(result.UnknownValues, "attack_history", "detection_history", "detections", "device_estimate",
            "last_updated", "location", "network", "operator");
        Assert.Equal(json, result.ToJson());
    }

    [Fact]
    public void NullErrorIsNoError()
    {
        var result = IpResult.FromJson("""{ "error": null, "detections": { "vpn": true } }""");

        Assert.Null(result.Error);
        Assert.True(result.Detections?.Vpn);
        Assert.Empty(result.UnknownValues);
    }

    [Fact]
    public void MissingDetectionDiffersFromFalse()
    {
        var result = IpResult.FromJson("""{ "detections": { "vpn": false } }""");

        Assert.NotNull(result.Detections);
        Assert.NotNull(result.Detections.Vpn);
        Assert.False(result.Detections.Vpn);
        Assert.Null(result.Detections.Proxy);
    }

    [Fact]
    public void UnexpectedValuesStayReadable()
    {
        // Arrange
        const string json = """
            {
                "network": { "asn": 15169, "provider": "Example", "type": "Satellite", "carrier": "New" },
                "location": {
                    "city_name": ["Seattle"],
                    "latitude": 1e999,
                    "longitude": "-122.246",
                    "currency": { "name": "Dollar", "code": 840, "digits": 2 }
                },
                "device_estimate": [1, 2],
                "detections": {
                    "vpn": true,
                    "tor": "no",
                    "risk": "33",
                    "confidence": 33.5,
                    "first_seen": "2026-06-26T22:08:47\ud800Z",
                    "last_seen": "2026-06-26T22:08:47",
                    "times_seen": 99999999999999999999
                },
                "detection_history": { "delisted": 1, "delist_datetime": 1766375358, "reason": "expired" },
                "operator": {
                    "name": "Example",
                    "services": ["datacenter_vpns", 5],
                    "protocols": ["WireGuard", "\ud800"],
                    "policies": { "logging": false, "free_access": "yes", "refunds": true },
                    "founded": 2020
                },
                "last_updated": "\ud800",
                "score": { "new": true }
            }
            """;

        // Act
        var result = IpResult.FromJson(json);

        // Assert
        Assert.NotNull(result.Network);
        Assert.Null(result.Network.Asn);
        Assert.Equal("Example", result.Network.Provider);
        Assert.Equal("Satellite", result.Network.Type);
        AssertUnknown(result.Network.UnknownValues, "asn", "carrier");
        Assert.Equal(15169, result.Network.UnknownValues["asn"].GetInt32());

        Assert.NotNull(result.Location);
        Assert.Null(result.Location.CityName);
        Assert.Null(result.Location.Latitude);
        Assert.Null(result.Location.Longitude);
        AssertUnknown(result.Location.UnknownValues, "city_name", "latitude", "longitude");

        Assert.NotNull(result.Location.Currency);
        Assert.Equal("Dollar", result.Location.Currency.Name);
        Assert.Null(result.Location.Currency.Code);
        AssertUnknown(result.Location.Currency.UnknownValues, "code", "digits");

        Assert.NotNull(result.Detections);
        Assert.True(result.Detections.Vpn);
        Assert.Null(result.Detections.Tor);
        Assert.Null(result.Detections.Risk);
        Assert.Null(result.Detections.Confidence);
        Assert.Null(result.Detections.FirstSeen);
        Assert.Null(result.Detections.LastSeen);
        Assert.Null(result.Detections.TimesSeen);
        AssertUnknown(result.Detections.UnknownValues, "confidence", "first_seen", "last_seen", "risk", "times_seen", "tor");
        Assert.Equal("33", result.Detections.UnknownValues["risk"].GetString());

        Assert.NotNull(result.DetectionHistory);
        Assert.Null(result.DetectionHistory.Delisted);
        Assert.Null(result.DetectionHistory.DelistDateTime);
        AssertUnknown(result.DetectionHistory.UnknownValues, "delist_datetime", "delisted", "reason");

        Assert.NotNull(result.Operator);
        Assert.Equal("Example", result.Operator.Name);
        Assert.Null(result.Operator.Services);
        Assert.Null(result.Operator.Protocols);
        AssertUnknown(result.Operator.UnknownValues, "founded", "protocols", "services");
        Assert.Equal("""["datacenter_vpns", 5]""", result.Operator.UnknownValues["services"].GetRawText());

        Assert.NotNull(result.Operator.Policies);
        Assert.False(result.Operator.Policies.Logging);
        Assert.Null(result.Operator.Policies.FreeAccess);
        AssertUnknown(result.Operator.Policies.UnknownValues, "free_access", "refunds");

        Assert.Null(result.DeviceEstimate);
        Assert.Null(result.LastUpdated);
        AssertUnknown(result.UnknownValues, "device_estimate", "last_updated", "score");

        Assert.Equal(json, result.ToJson());
    }

    // No recorded answer has an attack history with content, so these entries follow the documentation of the API.
    [Fact]
    public void AttackHistoryKeepsValidCounts()
    {
        // Arrange and act
        var complete = IpResult.FromJson("""{ "attack_history": { "login_attempt": 5 } }""");
        var partial = IpResult.FromJson("""{ "attack_history": { "login_attempt": 5, "registration_attempt": "many" } }""");
        var empty = IpResult.FromJson("""{ "attack_history": {} }""");
        var array = IpResult.FromJson("""{ "attack_history": [] }""");

        // Assert
        Assert.NotNull(complete.AttackHistory);
        Assert.Equal(5, complete.AttackHistory["login_attempt"]);
        Assert.Empty(complete.UnknownValues);

        Assert.NotNull(partial.AttackHistory);
        Assert.Equal(5, Assert.Single(partial.AttackHistory).Value);
        Assert.Equal("many", partial.UnknownValues["attack_history"].GetProperty("registration_attempt").GetString());

        Assert.NotNull(empty.AttackHistory);
        Assert.Empty(empty.AttackHistory);
        Assert.Empty(empty.UnknownValues);

        Assert.Null(array.AttackHistory);
        AssertUnknown(array.UnknownValues, "attack_history");
    }

    [Fact]
    public void RecordedEntriesSurviveARoundTrip()
    {
        // Arrange
        string[] fileNames =
        [
            "address-forms.json",
            "batch-hosting-vpn-clean.json",
            "batch-with-invalid-address.json",
            "batch-with-reusable-email.json",
            "error-no-valid-address.http400.json",
            "ipv6-and-email.json"
        ];
        var entries = 0;

        foreach (var fileName in fileNames)
        {
            using var document = JsonDocument.Parse(RecordedAnswers.Read(fileName));
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                    continue;

                // Act
                var json = property.Value.GetRawText();
                object result;
                string copy;
                if (property.Name.Contains('@'))
                {
                    var email = EmailResult.FromJson(json);
                    (result, copy) = (email, email.ToJson());
                }
                else
                {
                    var ip = IpResult.FromJson(json);
                    (result, copy) = (ip, ip.ToJson());
                }

                // Assert
                Assert.Equal(json, copy);
                AssertNothingUnknown(result, $"{fileName}, {property.Name}");
                entries++;
            }
        }

        // Without this number, the test would also pass when it reads no entry at all.
        Assert.Equal(15, entries);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData("{")]
    public void TextThatIsNoObjectIsRejected(string json)
    {
        Assert.ThrowsAny<JsonException>(() => IpResult.FromJson(json));
        Assert.ThrowsAny<JsonException>(() => EmailResult.FromJson(json));
        Assert.Throws<ArgumentNullException>("json", () => IpResult.FromJson(null!));
        Assert.Throws<ArgumentNullException>("json", () => EmailResult.FromJson(null!));
    }

    [Fact]
    public void TextWithInvalidCharactersIsRejected()
    {
        // An attribute cannot hold the last text, because its character is not valid on its own.
        string[] texts =
        [
            """{ "\ud800": 1 }""",
            """{ "detections": { "\ud800": 1 } }""",
            "{ \"error\": \"\ud800\" }"
        ];

        foreach (var json in texts)
        {
            Assert.ThrowsAny<JsonException>(() => IpResult.FromJson(json));
            Assert.ThrowsAny<JsonException>(() => EmailResult.FromJson(json));
        }
    }

    [Fact]
    public void UnknownValuesCannotBeChanged()
    {
        var result = IpResult.FromJson("""{ "new": 1, "detections": {} }""");

        var filled = Assert.IsAssignableFrom<IDictionary<string, JsonElement>>(result.UnknownValues);
        var empty = Assert.IsAssignableFrom<IDictionary<string, JsonElement>>(result.Detections?.UnknownValues);

        Assert.Throws<NotSupportedException>(filled.Clear);
        Assert.Throws<NotSupportedException>(empty.Clear);
        Assert.Single(result.UnknownValues);
    }

    private static void AssertUnknown(IReadOnlyDictionary<string, JsonElement> unknownValues, params string[] keys)
        => Assert.Equal(keys, unknownValues.Keys.Order(StringComparer.Ordinal));

    // Checks the result and, through its properties, every section below it.
    private static void AssertNothingUnknown(object section, string path)
    {
        foreach (var property in section.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var value = property.GetValue(section);
            if (property.Name == "UnknownValues")
            {
                var unknownValues = Assert.IsAssignableFrom<IReadOnlyDictionary<string, JsonElement>>(value);
                Assert.True(unknownValues.Count == 0, $"{path} has unknown values: {string.Join(", ", unknownValues.Keys)}");
            }
            else if (value != null && property.PropertyType.Assembly == typeof(IpResult).Assembly)
            {
                AssertNothingUnknown(value, $"{path}.{property.Name}");
            }
        }
    }
}
