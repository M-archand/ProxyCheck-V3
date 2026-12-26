# ProxyCheck

This is a .NET class library for the website [ProxyCheck.io](https://proxycheck.io/). It checks IP addresses for proxies and VPNs, and email addresses for disposable providers.

This package is not on nuget.org. The package with the ID `ProxyCheck` there is the original project by hollow87.

## Requirements

The library needs .NET 10 or later. Use the runtime 10.0.16 or later, because older 10.0 versions have known vulnerabilities in the JSON parser.

## Usage

The package ID and the namespace are both `ProxyCheck`.

```csharp
using ProxyCheck;

var client = new ProxyCheckClient(httpClientFactory, "your-api-key");

var result = await client.QueryAsync("104.16.255.200");
```

`httpClientFactory` is an `IHttpClientFactory`, for example the one that dependency injection provides after `services.AddHttpClient()`.

`QueryAsync` accepts IP addresses and email addresses, also both in one query. `result.Results` is a dictionary from `IPAddress` to the result for that address. `result.EmailResults` is a dictionary from the email address, exactly as it was passed, to its result.

To cancel a query without a tag, name the parameter: `QueryAsync("8.8.8.8", cancellationToken: token)`. A cancelled query throws an `OperationCanceledException`.

The email example and the error example below use the `client` from this example. The cache example creates its own. `ip` is an `IPAddress`.

### Check an email address

```csharp
using ProxyCheck;

var result = await client.QueryAsync("test@example.com");

var isDisposable = result.EmailResults["test@example.com"].IsDisposable == true;
```

`IsDisposable` is `null` when the address was not checked. `isDisposable` is `false` then too, so read `IsDisposable` itself if you need to tell the two cases apart.

### Handle errors

```csharp
using ProxyCheck;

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
```

If the query fails, `QueryAsync` throws a `ProxyCheckException`. Its message names the cause. `Status` is `Denied` or `Error`, `StatusCode` is the HTTP status code, and `ApiMessage` is the text of the API. Each of the three is `null` if that part did not arrive. You can set all three with an object initializer, for example to create the exception in your own tests. Text that is neither an IP address nor an email address throws an `ArgumentException` instead.

A returned result has the `Status` `OK` or `Warning`, but a single address can still have no answer. Its `Error` says why, and `Detections` and the other sections are `null`. If `Detections` is `null`, the address was not checked, even when `Error` is `null` too. A single value such as `Anonymous` can also be `null`, and then the answer has no such value. "Not checked" does not mean clean, so decide for yourself what to do with such an address.

`Detections.Anonymous` covers proxies, VPNs and Tor. An address that only belongs to a hosting provider gives `allow` in this example. `Detections.Hosting` is `true` for it.

The documentation of the API does not say whether `Anonymous` includes compromised devices and scrapers. If you want to block these, check `Detections.Compromised` and `Detections.Scraper` as well.

### Use a cache

```csharp
using ProxyCheck;

var cache = new SimpleInMemoryCache(TimeSpan.FromMinutes(10));
var client = new ProxyCheckClient(httpClientFactory, "your-api-key", cache);

var first = await client.QueryAsync("8.8.8.8");
var second = await client.QueryAsync("8.8.8.8"); // from the cache, without a request
```

Without an argument, `SimpleInMemoryCache` keeps an entry for one hour. An entry can end earlier, at the date when the detection of the address expires. An address whose `Detections` is `null` is not stored, so the next query asks the API again.

If the cache throws an exception, the query still returns its results, and `CacheException` of the result holds the exception.

To use another cache, for example a distributed one, implement `IProxyCheckCacheProvider`. If it stores text, write each entry with `ToJson()` of `IpResult` or `EmailResult`, and read it with `FromJson` of the same type. Do not use `JsonSerializer` for this. `FromJson` reads its text without an error, but values can be lost. Depending on the options of `JsonSerializer`, an address then comes back as not checked or with only a part of its values, for example without `DetectionHistory.DelistDateTime`. Your provider also handles the expiry itself, because the library does not check how old an entry from it is. The remarks of `IProxyCheckCacheProvider` say how to use `DelistDateTime` for this. Without it, the provider can return a detection that has expired.

### What a result contains

Each entry in `Results` is an `IpResult`:

| Property | Content |
|----------|---------|
| `Network` | ASN, provider, organisation, address range, host name and type of the network |
| `Location` | Continent, country, region, city, coordinates, time zone and currency |
| `Detections` | Whether the address is a proxy, a VPN, a part of the Tor network and so on, with a risk score |
| `DetectionHistory` | When the detection expires or expired |
| `AttackHistory` | How often each kind of attack came from the address |
| `Operator` | The operator of the proxy or VPN service |
| `DeviceEstimate` | How many devices the API estimates behind the address and in its subnet |
| `LastUpdated` | When the API last updated the data |
| `Error` | Why there is no result for the address |
| `UnknownValues` | Values that the API sent and no other property holds |

Each section can be `null`, and so can a single value in it. An `EmailResult` has only `Detections`, `IsDisposable`, `Error` and `UnknownValues`.

### Client settings

These are properties of `ProxyCheckClient`:

- `ApiKey`: the key for the API. The default is an empty text.
- `CacheProvider`: the cache. The default is `null`, which means that every query goes to the API.
- `IncludeNode`: whether `Node` of the result names the server that answered. The default is `false`.
- `DayLimit`: how old a detection may be, from 0.01 to 60 days. The default is `null`, which leaves the limit to the API.

## Migrate from 2.0.0 to 3.0.0

The package and namespace `Topgg.ProxyCheck` are now `ProxyCheck`, and the class `ProxyCheck` is now `ProxyCheckClient`.

If you used the package under its old name, change these names first. Version 3.0.0 needs .NET 10, and a project for an older .NET gets the error `NU1202`.

The compiler finds the changes in the tables below. The errors `CS0509` (a class derives from a sealed class) and `CS0535` (an own cache provider lacks the new methods) hide other errors until you fix them. Nothing reports the changes in the last list, "Changes that the compiler does not report", so read it completely.

### Replace `IsProxy`

```csharp
// 2.0.0
var client = new ProxyCheckClient(httpClientFactory, "your-api-key")
{
    IncludeVPN = true,
    UseTLS = true
};
var result = await client.QueryAsync(ip);

var blocked = result.Results[ip].IsProxy;
```

```csharp
// 3.0.0
var client = new ProxyCheckClient(httpClientFactory, "your-api-key");
var result = await client.QueryAsync(ip);

var anonymous = result.Results[ip].Detections?.Anonymous;
var notChecked = anonymous == null;
var blocked = anonymous == true;
```

`ip` is an `IPAddress`. `blocked` is `false` for an address that was not checked, so look at `notChecked` too.

**`IsProxy` has no exact replacement. Do not replace it with `Detections.Proxy`, because VPNs can then pass without notice.** `Detections.Proxy` is `false` for an address that is only a VPN.

- If you used `IncludeVPN = true`, read `Detections.Anonymous`. It covers proxies, VPNs and Tor, and proxycheck.io recommends it as the replacement.
- If you did not use `IncludeVPN`, version 2.0.0 did not report an address that is only a VPN. `Detections.Anonymous` reports it too. To let such an address pass, check `Proxy`, `Tor`, `Compromised` and `Scraper` instead. This check still reports a VPN that is also a proxy, a part of the Tor network, compromised or a scraper, because an address can have several of these values at the same time.
- Version 2.0.0 with `IncludeVPN` could report the address of a hosting provider as a VPN. Version 3.0.0 has the separate value `Detections.Hosting` for it, and `Anonymous` can be `false`.
- `Detections` or a value in it can be `null`. This means not checked, not clean.
- The documentation of the API does not say whether `Anonymous` includes compromised devices and scrapers. If you want to block these, check `Compromised` and `Scraper` as well.
- The risk scale is new. A VPN had a base score of 66 to 73 and now has 50. Check every threshold.

### Renamed and removed members

**Results.** `ProxyCheckResult.IpResult` is now `IpResult`, and its values are in sections. A section can be `null`, so read it with `?.`.

| 2.0.0 | 3.0.0 |
|-------|-------|
| `ProxyCheckResult.IpResult` | `IpResult` |
| `IsProxy` with `IncludeVPN = true` | `Detections.Anonymous` |
| `IsProxy` without `IncludeVPN` | no exact replacement, see above |
| `ProxyType` | the values in `Detections`, and `Network.Type` for `Residential`, `Business`, `Wireless` and `Hosting`. The names of proxy protocols such as `SOCKS5` are removed |
| `RiskScore` | `Detections.Risk`, on a new scale |
| `ASN`, `Provider` | `Network.Asn`, `Network.Provider` |
| `Country`, `ISOCode`, `City` | `Location.CountryName`, `Location.CountryCode`, `Location.CityName` |
| `Latitude`, `Longitude` | `Location.Latitude`, `Location.Longitude` |
| `LastSeen`, `LastSeenUnix`, `LastSeenHuman` | `Detections.LastSeen`, a `DateTimeOffset?` |
| `Port` | removed |
| `ErrorMessage` | `Error` |
| `ExtensionData` | `UnknownValues`, without the entries of the addresses. `ExtensionData["message"]` is now `Message`, or `ApiMessage` of the exception |
| `Results` as `Dictionary` | `Results` as `IReadOnlyDictionary` |
| Setters of `Status`, `Node`, `QueryTime` and all other values, `new ProxyCheckResult()`, `new ProxyCheckResult.IpResult()` | removed. `IpResult.FromJson` creates the result for one address, for example in a test |
| Classes that derive from `ProxyCheckResult`, `IpResult` or `ProxyCheckRequestOptions` | not possible, the classes are sealed |

**Client and options.**

| 2.0.0 | 3.0.0 |
|-------|-------|
| `new ProxyCheckClient(apiKey)`, `new ProxyCheckClient(cacheProvider)`, `new ProxyCheckClient()` | `new ProxyCheckClient(httpClientFactory, apiKey, cacheProvider)` |
| `UseTLS` | removed, always HTTPS |
| `IncludeVPN`, `IncludeASN`, `IncludeLastSeen`, `IncludeTime` | removed. The data comes without an option: `Detections`, `Network`, `Detections.LastSeen` and `QueryTime` |
| `RiskLevel`, `RiskLevel.Disabled`, `RiskLevel.Enable`, `RiskLevel.EnableWithAttackData` | removed. The data comes without an option: `Detections.Risk` and `AttackHistory` |
| `UseInference`, `IncludePort` | removed |
| `DayLimit` as `int`, default 7 | `DayLimit` as `double?`, default `null` |
| `QueryAsync(ipAddress: "...")`, `QueryAsync(ipAddresses: ["..."])` with text | `QueryAsync(address: "...")`, `QueryAsync(addresses: ["..."])` |
| `Func<string, string, Task<ProxyCheckResult>> query = client.QueryAsync` | a lambda: `(address, tag) => client.QueryAsync(address, tag)` |

**Cache provider.** This concerns you only if you wrote your own `IProxyCheckCacheProvider`.

| 2.0.0 | 3.0.0 |
|-------|-------|
| `Get(ipAddress, options)` | `GetAsync(ipAddress, options, cancellationToken)`, and the same method for an email address |
| `Set(ipAddress, options, result)` | `SetAsync(ipAddress, options, result, cancellationToken)`, and the same method for an email address |

`ToJson()` and `FromJson` of `IpResult` and `EmailResult` are the only format for a provider that stores text. `FromJson` also reads text from `JsonSerializer` without an error, but values can be lost: an address then comes back as not checked or with only a part of its values. The provider also handles the expiry itself, as "Use a cache" describes.

### Changes that the compiler does not report

Old code still compiles after these changes, but it behaves differently:

- **HTTPS:** every query goes to `https://proxycheck.io/v3/`. Version 2.0.0 used HTTP unless `UseTLS` was set, so a firewall must now allow port 443.
- **Refused queries:** when the API refuses a query, `QueryAsync` throws a `ProxyCheckException`. Version 2.0.0 returned a result with the `Status` `Denied` or `Error`, so code that checks for these never finds them now. An answer without a known `status` throws too, while 2.0.0 reported an answer that had no `status` as `OK`. In all these cases, results from the cache are not returned either, and `InnerException` is `null`. In 2.0.0, a `ProxyCheckException` always had an `InnerException`.
- **Addresses without an answer:** `Results` has an entry for every IP address of the query, even if the API sent nothing about it. `Error` is then set and `Detections` is `null`. `ContainsKey` and `TryGetValue` do not show that an address was checked, so read `Detections` instead. They did not show it in 2.0.0 either, because an address with an error of the API had an entry there that looked clean. Version 2.0.0 also stored this entry in the cache. Version 3.0.0 does not store an address whose `Detections` is `null`, so every query for it sends a request.
- **Risk score:** `Detections.Risk` uses a new scale. The base score of a VPN was 66 to 73 and is now 50, so an old threshold can let VPNs pass.
- **Day limit:** if `DayLimit` is not set, the library sends no limit, and the API uses its own default, which can be shorter than 7 days. Version 2.0.0 sent 7 days, and `DayLimit = 7` sends this value again. A value outside 0.01 to 60 now throws an `ArgumentOutOfRangeException`.
- **Text with `@`:** an email address is now a valid query. Its result is in `EmailResults`, and `Results` is empty. Version 2.0.0 threw an `ArgumentException`. If your code relies on this exception to reject such input, check for `@` yourself.
- **Text forms of IP addresses:** some forms that 2.0.0 accepted now throw an `ArgumentException`. These are short, octal and hexadecimal IPv4 forms such as `1`, `127.1`, `010.0.0.1` and `0x7f.0.0.1`, brackets as in `[::1]` and `[::1]:80`, leading zeros as in `::ffff:8.8.8.010`, and a comma, `;`, `|`, white space or a control character after the scope of an IPv6 address. `null` inside an array of texts still throws an `ArgumentException`.
- **Number and form of the addresses:** more than 1,000 different addresses in one query throw an `ArgumentException`, so split larger queries. A repeated address is sent once, an IPv4-mapped IPv6 address is sent as IPv4, and a scope is not sent. `Results` still has the result under the `IPAddress` that you passed.
- **Errors of the cache provider:** an exception of the provider no longer reaches your code. The query returns its results, and `CacheException` holds the exception. Check this property if you want to notice a broken cache.
- **Client factory and `null`:** an exception from `CreateClient()` now arrives inside a `ProxyCheckException`. A null `IHttpClientFactory` throws an `ArgumentNullException` in the constructor, not at the first query. A null `IPAddress` throws an `ArgumentNullException`, and `null` inside an `IPAddress[]` an `ArgumentException`, instead of a `NullReferenceException`.
- **`SimpleInMemoryCache`:** an entry can end before the maximum age, at `DetectionHistory.DelistDateTime`, and the cache keeps an entry of its own for each `DayLimit`. A negative maximum age throws an `ArgumentOutOfRangeException`, while it turned the cache off in 2.0.0. Use `TimeSpan.Zero` for no caching, which works in both versions, or `TimeSpan.MaxValue` for no limit. `TimeSpan.MaxValue` works only from 3.0.0 on, so change it together with the upgrade. In your own provider, `==` on two `ProxyCheckRequestOptions` now compares their values, not the references.
- **`Node` and `QueryTime`:** both are `null` when every result came from the cache. Version 2.0.0 set `Node` to `CACHE` if `IncludeNode` was on, and `QueryTime` to the time of the lookup. After a request, `QueryTime` now has a value without any option.
- **Messages and timeouts:** the messages of `ProxyCheckException` are new and name the cause, so a search for a text such as "Bad JSON from server" finds nothing. The message of a transport error can have two sentences. A resilience handler reports a timeout with its own exception, such as `TimeoutRejectedException` of Polly, which is then the `InnerException`. A retry that looks only for an inner `TimeoutException` misses this one, and also a timeout during which the request failed with a transport error.
- **JSON:** `JsonSerializer.Serialize` of a `ProxyCheckResult` throws a `NotSupportedException` when `Results` has an entry, for example when a web endpoint returns the result. Copy the values that you need into a class of your own. `JsonSerializer.Deserialize` of a `ProxyCheckResult` always throws. An own cache provider must store single entries with `IpResult.ToJson()` or `EmailResult.ToJson()` and read them with `FromJson`. With `JsonSerializer`, a detected proxy can come back as not checked or with only a part of its values, without an error, or the cache never gives a hit. Entries that your cache stored as JSON with 2.0.0 count as not checked, so clear the cache or use a new key prefix.
- **Compiled assemblies:** compile every assembly again that uses 2.0.0. Otherwise it fails at run time with a `MissingMethodException`, or with a `FileNotFoundException` if it was compiled against the package under its old name.

## License

The library is licensed under [GPL-3.0](https://github.com/M-archand/ProxyCheck-V3/blob/master/LICENSE).
