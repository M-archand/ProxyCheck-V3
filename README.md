# ProxyCheck

This is a class library to enable simple use of the website [ProxyCheck.io](https://proxycheck.io/) from any supported .NET langauge.

## Usage

The package ID and the namespace are both `ProxyCheck`.

```csharp
using ProxyCheck;

var client = new ProxyCheckClient(httpClientFactory, "your-api-key");

var result = await client.QueryAsync("104.16.255.200");
```

`httpClientFactory` is an `IHttpClientFactory`, for example the one that dependency injection provides after `services.AddHttpClient()`.

`QueryAsync` accepts IP addresses and email addresses, also both in one query. `result.Results` is a dictionary from `IPAddress` to the result for that address. `result.EmailResults` is a dictionary from the email address, exactly as it was passed, to its result.

If the query fails, `QueryAsync` throws a `ProxyCheckException`. Its message names the cause. `Status` is `Denied` or `Error`, `StatusCode` is the HTTP status code, and `ApiMessage` is the text of the API. Each of the three is `null` if that part did not arrive. A returned result has the `Status` `OK` or `Warning`. Check `Error` of each result. If it is not `null`, it says why there is no answer for this address, and `Detections` and the other sections are `null`. If `Detections` is `null`, the address was not checked, even when `Error` is `null` too.

This package is not on nuget.org. The package with the ID `ProxyCheck` there is the original project by hollow87.

## Rename

The package and namespace `Topgg.ProxyCheck` are now `ProxyCheck`, and the class `ProxyCheck` is now `ProxyCheckClient`.
