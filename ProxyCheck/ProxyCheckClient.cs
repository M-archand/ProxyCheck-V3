using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ProxyCheck
{
    /// <summary>
    /// Client for the proxycheck.io v3 API. It checks IP addresses and email addresses
    /// </summary>
    /// <remarks>
    /// A blocking call of <c>QueryAsync</c> does not deadlock on a thread with a synchronization context, such as a UI
    /// thread, if the cache provider and the handlers of the client factory meet the condition in the remarks of
    /// <see cref="IProxyCheckCacheProvider"/>.
    /// </remarks>
    public class ProxyCheckClient
    {
        private const string ProxyCheckUrl = "https://proxycheck.io/v3/";
        private const string ApiVersion = "24-June-2026";
        private const int MaxAddresses = 1000;

        // The library adds these entries itself, for an address that the API left out of its answer.
        private const string NoAnswerJson = """{"error":"The API sent no result for this address."}""";
        private static readonly IpResult NoIpAnswer = IpResult.FromJson(NoAnswerJson);
        private static readonly EmailResult NoEmailAnswer = EmailResult.FromJson(NoAnswerJson);

        private readonly IHttpClientFactory _clientFactory;
        private ProxyCheckRequestOptions _options = new();

        // The cache during one query. After a failure it is not used again, so a query waits for one failure at most.
        // Only the token tells a cancellation from a failure, because a provider can ignore the token, and it can also
        // throw a cancellation of its own.
        private sealed class QueryCache(IProxyCheckCacheProvider? provider, ProxyCheckRequestOptions options,
            CancellationToken cancellationToken)
        {
            public Exception? Failure { get; private set; }

            public Task<IpResult?> GetAsync(IPAddress ip)
                => ReadAsync(p => p.GetAsync(ip, options, cancellationToken));

            public Task<EmailResult?> GetAsync(string email)
                => ReadAsync(p => p.GetAsync(email, options, cancellationToken));

            public Task SetAsync(IPAddress ip, IpResult result)
                => WriteAsync(p => p.SetAsync(ip, options, result, cancellationToken));

            public Task SetAsync(string email, EmailResult result)
                => WriteAsync(p => p.SetAsync(email, options, result, cancellationToken));

            private async Task<T?> ReadAsync<T>(Func<IProxyCheckCacheProvider, ValueTask<T?>> read) where T : class
            {
                if (provider == null || Failure != null)
                    return null;

                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    return await read(provider).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Failure = e;
                    return null;
                }
            }

            private async Task WriteAsync(Func<IProxyCheckCacheProvider, ValueTask> write)
            {
                if (provider == null || Failure != null)
                    return;

                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await write(provider).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Failure = e;
                }
            }
        }

        /// <summary>
        /// Creates the ProxyCheckClient object with optional API key and cache provider
        /// </summary>
        /// <param name="clientFactory">HttpClient factory to use</param>
        /// <param name="apiKey">API key to use</param>
        /// <param name="cacheProvider">Cache provider to use</param>
        /// <exception cref="ArgumentNullException">The factory is null</exception>
        public ProxyCheckClient(IHttpClientFactory clientFactory, string? apiKey = "",
            IProxyCheckCacheProvider? cacheProvider = null)
        {
            if (clientFactory == null)
                throw new ArgumentNullException(nameof(clientFactory));

            if (apiKey == null)
                apiKey = string.Empty;

            ApiKey = apiKey;
            CacheProvider = cacheProvider;
            _clientFactory = clientFactory;
        }

        /// <summary>
        /// The cache provider to use, or null to query the API every time
        /// (Default: null)
        /// </summary>
        public IProxyCheckCacheProvider? CacheProvider { get; set; }

        /// <summary>
        /// The API key to use with the query
        /// (Default: String.Empty)
        /// </summary>
        public string ApiKey { get; set; }

        /// <summary>
        /// Includes the answering node in the reply
        /// (Default: false)
        /// </summary>
        public bool IncludeNode { get; set; }

        /// <summary>
        /// How old a detection may be, in days from 0.01 to 60. Null leaves the limit to the API
        /// (Default: null)
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is outside 0.01 to 60</exception>
        public double? DayLimit
        {
            get => _options.DayLimit;
            set => _options = new ProxyCheckRequestOptions { DayLimit = value };
        }

        /// <summary>
        /// Checks an IP address or an email address
        /// </summary>
        /// <param name="address">The IP address or email address to check. An IPv4 address has four decimal numbers without
        /// leading zeros, and an IPv6 address has no brackets, commas, semicolons, vertical bars, white space or control
        /// characters</param>
        /// <param name="tag">Optional tag</param>
        /// <param name="cancellationToken">Token to cancel the query</param>
        /// <exception cref="ArgumentNullException">The text is null</exception>
        /// <exception cref="ArgumentException">The text is neither an IP address in an accepted form nor an email
        /// address</exception>
        /// <exception cref="ProxyCheckException">The API denies the query or reports an error, no answer arrives, or the
        /// answer cannot be read</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(string address, string tag = "",
            CancellationToken cancellationToken = default)
        {
            if (address == null)
                throw new ArgumentNullException(nameof(address));

            return await QueryTextAsync([address], nameof(address), tag, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Checks an IP address
        /// </summary>
        /// <param name="ipAddress">The IP address to check</param>
        /// <param name="tag">Optional tag</param>
        /// <param name="cancellationToken">Token to cancel the query</param>
        /// <exception cref="ArgumentNullException">The address is null</exception>
        /// <exception cref="ProxyCheckException">The API denies the query or reports an error, no answer arrives, or the
        /// answer cannot be read</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(IPAddress ipAddress, string tag = "",
            CancellationToken cancellationToken = default)
        {
            if (ipAddress == null)
                throw new ArgumentNullException(nameof(ipAddress));

            return await QueryCoreAsync([ipAddress], [], nameof(ipAddress), tag, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Checks IP addresses and email addresses, also both in one query
        /// </summary>
        /// <param name="addresses">The IP addresses and email addresses to check, at most 1,000 different ones and none of
        /// them null. An IPv4 address has four decimal numbers without leading zeros, and an IPv6 address has no
        /// brackets, commas, semicolons, vertical bars, white space or control characters</param>
        /// <param name="tag">Optional tag</param>
        /// <param name="cancellationToken">Token to cancel the query</param>
        /// <exception cref="ArgumentNullException">The array is null</exception>
        /// <exception cref="ArgumentException">The array is empty, has more than 1,000 different addresses, or contains null
        /// or a text that is neither an IP address in an accepted form nor an email address</exception>
        /// <exception cref="ProxyCheckException">The API denies the query or reports an error, no answer arrives, or the
        /// answer cannot be read</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(string[] addresses, string tag = "",
            CancellationToken cancellationToken = default)
        {
            if (addresses == null)
                throw new ArgumentNullException(nameof(addresses));

            if (addresses.Length == 0)
                throw new ArgumentException("Must have at least 1 address", nameof(addresses));

            return await QueryTextAsync(addresses, nameof(addresses), tag, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Checks IP addresses
        /// </summary>
        /// <param name="ipAddresses">The IP addresses to check, at most 1,000 different ones and none of them null</param>
        /// <param name="tag">Optional tag</param>
        /// <param name="cancellationToken">Token to cancel the query</param>
        /// <exception cref="ArgumentNullException">The array is null</exception>
        /// <exception cref="ArgumentException">The array is empty, has more than 1,000 different addresses, or contains
        /// null</exception>
        /// <exception cref="ProxyCheckException">The API denies the query or reports an error, no answer arrives, or the
        /// answer cannot be read</exception>
        /// <exception cref="OperationCanceledException">The token was cancelled</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(IPAddress[] ipAddresses, string tag = "",
            CancellationToken cancellationToken = default)
        {
            if (ipAddresses == null)
                throw new ArgumentNullException(nameof(ipAddresses));

            if (ipAddresses.Length == 0)
                throw new ArgumentException("Must contain at least 1 IP Address", nameof(ipAddresses));

            // The caller can change the array at any time, so the check and the query use the same copy.
            var copy = ipAddresses.ToArray();
            if (copy.Any(ip => ip == null))
                throw new ArgumentException("Must not contain null", nameof(ipAddresses));

            return await QueryCoreAsync(copy, [], nameof(ipAddresses), tag, cancellationToken).ConfigureAwait(false);
        }

        private async Task<ProxyCheckResult> QueryTextAsync(string[] addresses, string parameterName, string tag,
            CancellationToken cancellationToken)
        {
            var ipAddresses = new List<IPAddress>();
            var emailAddresses = new List<string>();
            foreach (var address in addresses)
            {
                if (address == null)
                    throw new ArgumentException("Must not contain null", parameterName);

                if (address.Contains('@'))
                {
                    if (!IsEmailAddress(address))
                        throw new ArgumentException($"`{address}` is not a valid email address", parameterName);

                    emailAddresses.Add(address);
                }
                else
                {
                    if (!TryParseIpAddress(address, out var ip))
                        throw new ArgumentException($"`{address}` is not a valid IP address", parameterName);

                    ipAddresses.Add(ip);
                }
            }

            return await QueryCoreAsync(ipAddresses, emailAddresses, parameterName, tag, cancellationToken)
                .ConfigureAwait(false);
        }

        // The addresses are lists that belong to this query, so the caller cannot change them while it runs.
        private async Task<ProxyCheckResult> QueryCoreAsync(IReadOnlyCollection<IPAddress> ipAddresses,
            IReadOnlyCollection<string> emailAddresses, string parameterName, string tag,
            CancellationToken cancellationToken)
        {
            // Two forms of one address are one lookup and one entry in the request.
            var ipMisses = ipAddresses.Select(Normalize).ToHashSet();
            var emailMisses = emailAddresses.ToHashSet();
            if (ipMisses.Count + emailMisses.Count > MaxAddresses)
                throw new ArgumentException($"Must contain at most {MaxAddresses} different addresses", parameterName);

            // Read every setting before the first await. A change during the query must not affect it.
            var options = _options;
            var cache = new QueryCache(CacheProvider, options, cancellationToken);
            var url = BuildRequestUrl(ApiKey, IncludeNode, options);

            cancellationToken.ThrowIfCancellationRequested();
            var ipResults = await FindAsync(ipMisses, cache.GetAsync).ConfigureAwait(false);
            var emailResults = await FindAsync(emailMisses, cache.GetAsync).ConfigureAwait(false);

            ApiAnswer? answer = null;
            if (ipMisses.Count + emailMisses.Count > 0)
            {
                using var response = await PostAsync(url, ipMisses, emailMisses, tag, cancellationToken)
                    .ConfigureAwait(false);
                answer = ReadAnswer(response, ipMisses, emailMisses);

                foreach (var ip in ipMisses)
                    ipResults.Add(ip, answer.Results.GetValueOrDefault(ip, NoIpAnswer));

                foreach (var email in emailMisses)
                    emailResults.Add(email, answer.EmailResults.GetValueOrDefault(email, NoEmailAnswer));

                // Without detections, the entry says nothing about the address, so the next query asks again.
                foreach (var (ip, result) in answer.Results)
                {
                    if (result.Error == null && result.Detections != null)
                        await cache.SetAsync(ip, result).ConfigureAwait(false);
                }

                foreach (var (email, result) in answer.EmailResults)
                {
                    if (result.Error == null && result.Detections != null)
                        await cache.SetAsync(email, result).ConfigureAwait(false);
                }
            }

            // Every address gets its result under the IPAddress that was passed.
            var results = new Dictionary<IPAddress, IpResult>();
            foreach (var ip in ipAddresses)
                results[ip] = ipResults[Normalize(ip)];

            return new ProxyCheckResult(results.AsReadOnly(), emailResults.AsReadOnly(), answer, cache.Failure);
        }

        // Returns the results from the cache, and leaves only the other addresses in the set.
        private static async Task<Dictionary<TKey, TResult>> FindAsync<TKey, TResult>(HashSet<TKey> addresses,
            Func<TKey, Task<TResult?>> find) where TKey : notnull where TResult : class
        {
            var hits = new Dictionary<TKey, TResult>();
            foreach (var address in addresses)
            {
                if (await find(address).ConfigureAwait(false) is { } hit)
                    hits.Add(address, hit);
            }

            addresses.ExceptWith(hits.Keys);
            return hits;
        }

        // The returned response has its whole body in memory, so it stays readable without the client.
        private async Task<HttpResponseMessage> PostAsync(string url, IReadOnlyCollection<IPAddress> ipAddresses,
            IReadOnlyCollection<string> emailAddresses, string tag, CancellationToken cancellationToken)
        {
            var postData = new Dictionary<string, string>
            {
                ["ips"] = string.Join(",", ipAddresses.Select(ip => ip.ToString()).Concat(emailAddresses))
            };
            if (!string.IsNullOrWhiteSpace(tag))
                postData.Add("tag", tag);

            try
            {
                using var client = _clientFactory.CreateClient();
                using var content = new FormUrlEncodedContent(postData);
                return await client.PostAsync(url, content, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                // HttpClient reports its own timeout as a cancellation too, so only the token tells them apart.
                cancellationToken.ThrowIfCancellationRequested();

                // The query string of the URL has the API key, so a message never names the URL.
                if (IsTimeout(e))
                    throw new ProxyCheckException("The request to proxycheck.io timed out.", e);

                // HttpClient often names the cause only in the innermost exception. A handler can do the opposite and put
                // an older error into its own exception. So the message has both texts.
                var cause = e.GetBaseException().Message;
                var text = e.Message.Contains(cause) ? e.Message : $"{e.Message} {cause}";
                throw new ProxyCheckException($"The request to proxycheck.io failed: {text}", e);
            }
        }

        // HttpClient reports its timeout as a cancellation. This contains a TimeoutException, or the HttpRequestException
        // with which the request failed while the timeout ended. The operating system reports its own timeout as a socket
        // error, and HttpClient puts it into an HttpRequestException. The outer type matters: while a circuit breaker is
        // open, a handler can put an older timeout into an exception of its own, although this query did not time out.
        private static bool IsTimeout(Exception e)
        {
            if (e is TimeoutException)
                return true;

            if (e is OperationCanceledException { InnerException: TimeoutException or HttpRequestException })
                return true;

            return e is HttpRequestException
                   && e.GetBaseException() is SocketException { SocketErrorCode: SocketError.TimedOut };
        }

        // The status in the body decides about success, not the HTTP status code.
        private static ApiAnswer ReadAnswer(HttpResponseMessage response, IEnumerable<IPAddress> ipAddresses,
            IEnumerable<string> emailAddresses)
        {
            var statusCode = response.StatusCode;
            ApiAnswer answer;
            try
            {
                using var stream = response.Content.ReadAsStream();
                var values = JsonSerializer.Deserialize(stream, ProxyJsonContext.Default.DictionaryStringJsonElement);
                if (values == null)
                    throw new JsonException("The answer is null.");

                answer = new ApiAnswer(values, ipAddresses, emailAddresses);
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException)
            {
                // InvalidOperationException: a key inside an entry has invalid characters.
                throw new ProxyCheckException($"The answer to the query is not valid JSON (HTTP {(int)statusCode}).", e)
                {
                    StatusCode = statusCode
                };
            }

            if (answer.Status is StatusResult.OK or StatusResult.Warning)
                return answer;

            var cause = answer.Status switch
            {
                StatusResult.Denied => "proxycheck.io denied the query",
                StatusResult.Error => "proxycheck.io reported an error",
                _ => "The answer to the query has no known status"
            };
            var text = answer.Message == null ? "." : $": {answer.Message}";
            throw new ProxyCheckException($"{cause} (HTTP {(int)statusCode}){text}")
            {
                Status = answer.Status,
                StatusCode = statusCode,
                ApiMessage = answer.Message
            };
        }

        /// <summary>
        /// Builds the request URL. Every option, including the API key, goes into the query
        /// string, escaped, so nothing ends up in the path (where HTTP tracing doesn't redact it).
        /// </summary>
        private static string BuildRequestUrl(string apiKey, bool includeNode, ProxyCheckRequestOptions options)
        {
            var query = new List<KeyValuePair<string, string>>();
            if (!string.IsNullOrWhiteSpace(apiKey))
                query.Add(new KeyValuePair<string, string>("key", apiKey));

            query.Add(new KeyValuePair<string, string>("ver", ApiVersion));
            if (includeNode)
                query.Add(new KeyValuePair<string, string>("node", "1"));

            if (options.DayLimit is { } days)
                query.Add(new KeyValuePair<string, string>("days", days.ToString(CultureInfo.InvariantCulture)));

            var queryString = string.Join(
                "&",
                query.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
            return $"{ProxyCheckUrl}?{queryString}";
        }

        // The form that is sent and cached: IPv4 for an IPv4-mapped IPv6 address, and no scope ID, because it only
        // has a meaning on this machine.
        private static IPAddress Normalize(IPAddress ip)
        {
            if (ip.IsIPv4MappedToIPv6)
                return ip.MapToIPv4();

            return ip.AddressFamily == AddressFamily.InterNetworkV6 ? new IPAddress(ip.GetAddressBytes()) : ip;
        }

        // IPAddress.TryParse also accepts other forms, such as 1 for 0.0.0.1, 010.0.0.1 for 8.0.0.1 and [::1]:80.
        private static bool TryParseIpAddress(string text, [NotNullWhen(true)] out IPAddress? ip)
        {
            if (!IPAddress.TryParse(text, out ip))
                return false;

            if (ip.AddressFamily == AddressFamily.InterNetwork)
                return text == ip.ToString();

            // .NET ignores the text after a scope, so a separator there could hide a second address.
            if (text.Contains('[')
                || text.Any(c => c is ',' or ';' or '|' || char.IsWhiteSpace(c) || char.IsControl(c)))
                return false;

            // An IPv6 address can end with an IPv4 address, and a scope name such as eth0.100 can have a dot too.
            var address = text.Split('%')[0];
            return !address.Contains('.') || TryParseIpAddress(address[(address.LastIndexOf(':') + 1)..], out _);
        }

        // A comma separates the addresses in the request, so it would turn one address into two.
        private static bool IsEmailAddress(string text)
        {
            var at = text.IndexOf('@');
            return at > 0
                   && at < text.Length - 1
                   && at == text.LastIndexOf('@')
                   && !text.Any(c => c == ',' || char.IsWhiteSpace(c) || char.IsControl(c));
        }
    }
}
