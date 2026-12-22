using System.Net;

namespace ProxyCheck.Tests;

/// <summary>
/// Records each call and runs a delegate for it, so that a test can let the call wait or fail. It never finds a result.
/// The name of a call is "get" or "set" with the address, for example "get 8.8.8.8"
/// </summary>
public sealed class DelegateCache(Func<string, CancellationToken, Task> onCall) : IProxyCheckCacheProvider
{
    public List<string> Calls { get; } = [];

    public ValueTask<IpResult?> GetAsync(IPAddress ipAddress, ProxyCheckRequestOptions options,
        CancellationToken cancellationToken = default)
        => FindNothing<IpResult>(Run($"get {ipAddress}", cancellationToken));

    public ValueTask SetAsync(IPAddress ipAddress, ProxyCheckRequestOptions options, IpResult result,
        CancellationToken cancellationToken = default)
        => new(Run($"set {ipAddress}", cancellationToken));

    public ValueTask<EmailResult?> GetAsync(string emailAddress, ProxyCheckRequestOptions options,
        CancellationToken cancellationToken = default)
        => FindNothing<EmailResult>(Run($"get {emailAddress}", cancellationToken));

    public ValueTask SetAsync(string emailAddress, ProxyCheckRequestOptions options, EmailResult result,
        CancellationToken cancellationToken = default)
        => new(Run($"set {emailAddress}", cancellationToken));

    // Not async: when the delegate throws at once, the call of the provider throws too and returns no task.
    private Task Run(string call, CancellationToken cancellationToken)
    {
        Calls.Add(call);
        return onCall(call, cancellationToken);
    }

    private static async ValueTask<T?> FindNothing<T>(Task call) where T : class
    {
        await call.ConfigureAwait(false);
        return null;
    }
}
