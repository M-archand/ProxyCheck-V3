using System.Net;

namespace ProxyCheck
{
    /// <summary>
    /// Stores query results per IP address and request options
    /// </summary>
    public interface IProxyCheckCacheProvider
    {
        /// <summary>
        /// Returns the cached result for the IP address, or null when there is none or it expired.
        /// </summary>
        ProxyCheckResult.IpResult? Get(IPAddress ipAddress, ProxyCheckRequestOptions options);

        /// <summary>
        /// Stores the result for the IP address, queried with the given options
        /// </summary>
        /// <param name="ipAddress">The IP address the result belongs to</param>
        /// <param name="options">The request options the result was queried with</param>
        /// <param name="result">The result to store</param>
        void Set(IPAddress ipAddress, ProxyCheckRequestOptions options, ProxyCheckResult.IpResult result);
    }
}
