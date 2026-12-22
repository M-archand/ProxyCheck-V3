using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;

namespace ProxyCheck
{
    /// <summary>
    /// Client for the proxycheck.io v3 API. It checks IP addresses and email addresses
    /// </summary>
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

        /// <summary>
        /// Creates the ProxyCheckClient object with optional API key and cache provider
        /// </summary>
        /// <remarks>
        /// This constructor is obsolete and will be removed in the future.
        /// Without the HttpClientFactory, the library will use a single HttpClient instance for all requests.
        /// This is not recommended for production use, since it doesn't respect DNS changes.
        /// </remarks>
        /// <param name="apiKey">API key to use</param>
        /// <param name="cacheProvider">Cache provider to use</param>
        [Obsolete("Use the constructor with IHttpClientFactory")]
        public ProxyCheckClient(string apiKey = "", IProxyCheckCacheProvider? cacheProvider = null)
            : this(new DefaultHttpClientFactory(), apiKey, cacheProvider)
        {
        }

        /// <summary>
        /// Creates the ProxyCheckClient object with optional API key and cache provider
        /// </summary>
        /// <param name="clientFactory">HttpClient factory to use</param>
        /// <param name="apiKey">API key to use</param>
        /// <param name="cacheProvider">Cache provider to use</param>
        public ProxyCheckClient(IHttpClientFactory clientFactory, string? apiKey = "",
            IProxyCheckCacheProvider? cacheProvider = null)
        {
            if (apiKey == null)
                apiKey = string.Empty;

            ApiKey = apiKey;
            CacheProvider = cacheProvider;
            _clientFactory = clientFactory;
        }

        /// <summary>
        /// Creates the ProxyCheckClient object with a cache provider and without an API key
        /// </summary>
        /// <remarks>
        /// This constructor is obsolete and will be removed in the future.
        /// </remarks>
        /// <param name="cacheProvider">Cache provider to use</param>
        [Obsolete("Use the constructor with IHttpClientFactory")]
        public ProxyCheckClient(IProxyCheckCacheProvider cacheProvider)
            : this("", cacheProvider)
        {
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
        /// <param name="address">The IP address or email address to check</param>
        /// <param name="tag">Optional tag</param>
        /// <exception cref="ArgumentNullException">The text is null</exception>
        /// <exception cref="ArgumentException">The text is neither an IP address nor an email address</exception>
        /// <exception cref="ProxyCheckException">An error has occurred</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(string address, string tag = "")
        {
            if (address == null)
                throw new ArgumentNullException(nameof(address));

            return await QueryTextAsync([address], nameof(address), tag);
        }

        /// <summary>
        /// Checks an IP address
        /// </summary>
        /// <param name="ipAddress">The IP address to check</param>
        /// <param name="tag">Optional tag</param>
        /// <exception cref="ProxyCheckException">An error has occurred</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(IPAddress ipAddress, string tag = "")
        {
            return await QueryAsync(new[] { ipAddress }, tag);
        }

        /// <summary>
        /// Checks IP addresses and email addresses, also both in one query
        /// </summary>
        /// <param name="addresses">The IP addresses and email addresses to check, at most 1,000 different ones</param>
        /// <param name="tag">Optional tag</param>
        /// <exception cref="ArgumentNullException">The array is null</exception>
        /// <exception cref="ArgumentException">The array is empty, has more than 1,000 different addresses, or contains a text
        /// that is neither an IP address nor an email address</exception>
        /// <exception cref="ProxyCheckException">An error has occurred</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(string[] addresses, string tag = "")
        {
            if (addresses == null)
                throw new ArgumentNullException(nameof(addresses));

            if (addresses.Length == 0)
                throw new ArgumentException("Must have at least 1 address", nameof(addresses));

            return await QueryTextAsync(addresses, nameof(addresses), tag);
        }

        /// <summary>
        /// Checks IP addresses
        /// </summary>
        /// <param name="ipAddresses">The IP addresses to check, at most 1,000 different ones</param>
        /// <param name="tag">Optional tag</param>
        /// <exception cref="ArgumentException">The array is empty or has more than 1,000 different addresses</exception>
        /// <exception cref="ProxyCheckException">An error has occurred</exception>
        /// <returns>Object describing the result.</returns>
        public async Task<ProxyCheckResult> QueryAsync(IPAddress[] ipAddresses, string tag = "")
        {
            if (!ipAddresses.Any())
                throw new ArgumentException("Must contain at least 1 IP Address", nameof(ipAddresses));

            return await QueryCoreAsync(ipAddresses.ToArray(), [], nameof(ipAddresses), tag);
        }

        private async Task<ProxyCheckResult> QueryTextAsync(string[] addresses, string parameterName, string tag)
        {
            var ipAddresses = new List<IPAddress>();
            var emailAddresses = new List<string>();
            foreach (var address in addresses)
            {
                if (address != null && address.Contains('@'))
                {
                    if (!IsEmailAddress(address))
                        throw new ArgumentException($"`{address}` is not a valid email address", parameterName);

                    emailAddresses.Add(address);
                }
                else
                {
                    if (!IPAddress.TryParse(address, out var ip))
                        throw new ArgumentException($"`{address}` is not a valid IP address", parameterName);

                    ipAddresses.Add(ip);
                }
            }

            return await QueryCoreAsync(ipAddresses, emailAddresses, parameterName, tag);
        }

        // The addresses are lists that belong to this query, so the caller cannot change them while it runs.
        private async Task<ProxyCheckResult> QueryCoreAsync(IReadOnlyCollection<IPAddress> ipAddresses,
            IReadOnlyCollection<string> emailAddresses, string parameterName, string tag)
        {
            // Two forms of one address are one lookup and one entry in the request.
            var ipMisses = ipAddresses.Select(Normalize).ToHashSet();
            var emailMisses = emailAddresses.ToHashSet();
            if (ipMisses.Count + emailMisses.Count > MaxAddresses)
                throw new ArgumentException($"Must contain at most {MaxAddresses} different addresses", parameterName);

            // Read every setting before the first await. A change during the query must not affect it.
            var cache = CacheProvider;
            var options = _options;
            var url = BuildRequestUrl(ApiKey, IncludeNode, options);

            var ipResults = new Dictionary<IPAddress, IpResult>();
            var emailResults = new Dictionary<string, EmailResult>();
            if (cache != null)
            {
                foreach (var ip in ipMisses)
                {
                    if (await cache.GetAsync(ip, options) is { } hit)
                        ipResults.Add(ip, hit);
                }

                foreach (var email in emailMisses)
                {
                    if (await cache.GetAsync(email, options) is { } hit)
                        emailResults.Add(email, hit);
                }

                ipMisses.ExceptWith(ipResults.Keys);
                emailMisses.ExceptWith(emailResults.Keys);
            }

            ApiAnswer? answer = null;
            if (ipMisses.Count + emailMisses.Count > 0)
            {
                answer = await SendAsync(url, ipMisses, emailMisses, tag, cache, options);
                var answered = answer.Status is StatusResult.OK or StatusResult.Warning;

                foreach (var ip in ipMisses)
                {
                    if (answer.Results.TryGetValue(ip, out var result))
                        ipResults.Add(ip, result);
                    else if (answered)
                        ipResults.Add(ip, NoIpAnswer);
                }

                foreach (var email in emailMisses)
                {
                    if (answer.EmailResults.TryGetValue(email, out var result))
                        emailResults.Add(email, result);
                    else if (answered)
                        emailResults.Add(email, NoEmailAnswer);
                }
            }

            // Every address gets its result under the IPAddress that was passed.
            var results = new Dictionary<IPAddress, IpResult>();
            foreach (var ip in ipAddresses)
            {
                if (ipResults.TryGetValue(Normalize(ip), out var result))
                    results[ip] = result;
            }

            return new ProxyCheckResult(results.AsReadOnly(), emailResults.AsReadOnly(), answer);
        }

        private async Task<ApiAnswer> SendAsync(string url, IReadOnlyCollection<IPAddress> ipAddresses,
            IReadOnlyCollection<string> emailAddresses, string tag, IProxyCheckCacheProvider? cache,
            ProxyCheckRequestOptions options)
        {
            using var client = _clientFactory.CreateClient();

            var postData = new Dictionary<string, string>
            {
                ["ips"] = string.Join(",", ipAddresses.Select(ip => ip.ToString()).Concat(emailAddresses))
            };
            if (!string.IsNullOrWhiteSpace(tag))
                postData.Add("tag", tag);

            using var content = new FormUrlEncodedContent(postData);

            try
            {
                using var response = await client.PostAsync(url, content);
                using var stream = await response.Content.ReadAsStreamAsync();
                var values = await JsonSerializer.DeserializeAsync(stream,
                    ProxyJsonContext.Default.DictionaryStringJsonElement);
                if (values == null)
                    throw new JsonException("The answer is null.");

                var answer = new ApiAnswer(values, ipAddresses, emailAddresses);
                if (cache != null)
                {
                    // Without detections, the entry says nothing about the address, so the next query asks again.
                    foreach (var (ip, result) in answer.Results)
                    {
                        if (result.Error == null && result.Detections != null)
                            await cache.SetAsync(ip, options, result);
                    }

                    foreach (var (email, result) in answer.EmailResults)
                    {
                        if (result.Error == null && result.Detections != null)
                            await cache.SetAsync(email, options, result);
                    }
                }

                return answer;
            }
            catch (JsonException e)
            {
                throw new ProxyCheckException("Bad JSON from server", e);
            }
            catch (Exception e)
            {
                throw new ProxyCheckException("Unknown state please check the inner exception.", e);
            }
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
