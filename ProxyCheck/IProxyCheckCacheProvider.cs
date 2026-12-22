using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace ProxyCheck
{
    /// <summary>
    /// Stores query results per address and request options
    /// </summary>
    /// <remarks>
    /// <para>The client never stores a result with an error or without detections, so the next query asks the API
    /// again.</para>
    /// <para>An exception while reading counts as a miss, and an exception while storing does not discard the answer.
    /// After the first exception, the rest of the query does not use the provider, and
    /// <see cref="ProxyCheckResult.CacheException"/> holds this exception.</para>
    /// <para>A provider handles the expiry itself. <see cref="DetectionHistory.DelistDateTime"/> is the recommended
    /// expiry when it is earlier than the provider's own limit. If this date has already passed,
    /// <see cref="DetectionHistory.Delisted"/> decides: when it is true, the listing is over, and only the provider's own
    /// limit counts. Otherwise the result is outdated and must not be returned.</para>
    /// <para>A provider should use <c>ConfigureAwait(false)</c> for every await. Otherwise a blocking call of
    /// <c>QueryAsync</c> on a thread with a synchronization context, such as a UI thread, can deadlock. The same applies to
    /// a <see cref="System.Net.Http.DelegatingHandler"/> of the client factory.</para>
    /// </remarks>
    public interface IProxyCheckCacheProvider
    {
        /// <summary>
        /// Returns the cached result for the IP address, or null when there is none or it expired
        /// </summary>
        /// <param name="ipAddress">The IP address to look up. An IPv4-mapped IPv6 address arrives as IPv4, and an IPv6
        /// address arrives without its scope ID</param>
        /// <param name="options">The request options of the query</param>
        /// <param name="cancellationToken">Token to cancel the lookup</param>
        /// <returns>The cached result, or null</returns>
        ValueTask<IpResult?> GetAsync(IPAddress ipAddress, ProxyCheckRequestOptions options,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Stores the result for the IP address, queried with the given options
        /// </summary>
        /// <param name="ipAddress">The IP address the result belongs to, in the same form as for the lookup</param>
        /// <param name="options">The request options the result was queried with</param>
        /// <param name="result">The result to store</param>
        /// <param name="cancellationToken">Token to cancel the write</param>
        /// <returns>A task that ends when the result is stored</returns>
        ValueTask SetAsync(IPAddress ipAddress, ProxyCheckRequestOptions options, IpResult result,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns the cached result for the email address, or null when there is none or it expired
        /// </summary>
        /// <param name="emailAddress">The email address to look up, exactly as it was passed to the query</param>
        /// <param name="options">The request options of the query</param>
        /// <param name="cancellationToken">Token to cancel the lookup</param>
        /// <returns>The cached result, or null</returns>
        ValueTask<EmailResult?> GetAsync(string emailAddress, ProxyCheckRequestOptions options,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Stores the result for the email address, queried with the given options
        /// </summary>
        /// <param name="emailAddress">The email address the result belongs to, exactly as it was passed to the query</param>
        /// <param name="options">The request options the result was queried with</param>
        /// <param name="result">The result to store</param>
        /// <param name="cancellationToken">Token to cancel the write</param>
        /// <returns>A task that ends when the result is stored</returns>
        ValueTask SetAsync(string emailAddress, ProxyCheckRequestOptions options, EmailResult result,
            CancellationToken cancellationToken = default);
    }
}
