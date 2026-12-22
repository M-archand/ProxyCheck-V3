using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Net;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The answer to a query
    /// </summary>
    public sealed class ProxyCheckResult
    {
        // Without an answer, every result came from the cache.
        internal ProxyCheckResult(IReadOnlyDictionary<IPAddress, IpResult> results,
            IReadOnlyDictionary<string, EmailResult> emailResults, ApiAnswer? answer, Exception? cacheException)
        {
            Results = results;
            EmailResults = emailResults;
            Status = answer == null ? StatusResult.OK : answer.Status!.Value;
            Message = answer?.Message;
            Node = answer?.Node;
            ApiVersion = answer?.ApiVersion;
            QueryTime = answer?.QueryTime;
            UnknownValues = answer?.UnknownValues ?? ReadOnlyDictionary<string, JsonElement>.Empty;
            CacheException = cacheException;
        }

        /// <summary>
        /// API status result, only <see cref="StatusResult.OK"/> or <see cref="StatusResult.Warning"/>. It is
        /// <see cref="StatusResult.OK"/> when every result came from the cache
        /// </summary>
        /// <remarks>
        /// <see cref="StatusResult.Denied"/> and <see cref="StatusResult.Error"/> appear only in
        /// <see cref="ProxyCheckException.Status"/>.
        /// </remarks>
        public StatusResult Status { get; }

        /// <summary>
        /// The message of the API about the query, or null when the API sent none
        /// </summary>
        public string? Message { get; }

        /// <summary>
        /// Answering node, or null when <see cref="ProxyCheckClient.IncludeNode"/> is off or every result came from the
        /// cache
        /// </summary>
        public string? Node { get; }

        /// <summary>
        /// The API version that answered, or null when every result came from the cache
        /// </summary>
        public string? ApiVersion { get; }

        /// <summary>
        /// The amount of time the query took on the server, or null when every result came from the cache
        /// </summary>
        /// <remarks>
        /// The documentation of the API names no unit. The library assumes milliseconds.
        /// </remarks>
        public TimeSpan? QueryTime { get; }

        /// <summary>
        /// The results for the IP addresses, by the address that was passed
        /// </summary>
        public IReadOnlyDictionary<IPAddress, IpResult> Results { get; }

        /// <summary>
        /// The results for the email addresses, by the text exactly as it was passed
        /// </summary>
        public IReadOnlyDictionary<string, EmailResult> EmailResults { get; }

        /// <summary>
        /// Values of the answer that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }

        /// <summary>
        /// The first exception of the cache provider during this query, from reading or storing, or null when there was
        /// none. The results are complete all the same
        /// </summary>
        public Exception? CacheException { get; }
    }
}
