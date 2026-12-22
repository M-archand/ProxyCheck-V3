# ProxyCheck

This is a class library to enable simple use of the website [ProxyCheck.io](https://proxycheck.io/) from any supported .NET langauge.

## Usage

The package ID and the namespace are both `ProxyCheck`.

```csharp
using ProxyCheck;

var client = new ProxyCheckClient(httpClientFactory, "your-api-key")
{
    UseTLS = true
};

var result = await client.QueryAsync("104.16.255.200");
```

`httpClientFactory` is an `IHttpClientFactory`, for example the one that dependency injection provides after `services.AddHttpClient()`. `result.Results` is a dictionary from `IPAddress` to the result for that address. Check `result.Status` first: if the API denies or fails the query, `QueryAsync` throws no exception, and `Results` has no entry for the queried address.

This package is not on nuget.org. The package with the ID `ProxyCheck` there is the original project by hollow87.

## Rename

The package and namespace `Topgg.ProxyCheck` are now `ProxyCheck`, and the class `ProxyCheck` is now `ProxyCheckClient`.
