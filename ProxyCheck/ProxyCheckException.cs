using System;
using System.Net;

namespace ProxyCheck
{
    /// <summary>
    /// Thrown when the API denies the query or reports an error, when no answer arrives, or when the answer cannot be
    /// read
    /// </summary>
    /// <remarks>
    /// <para>Results that the same query already found in the cache are not included. They stay in the cache, and a query
    /// for these addresses alone still works.</para>
    /// <para>After a timeout of <c>HttpClient</c>, <see cref="Exception.InnerException"/> is an
    /// <see cref="OperationCanceledException"/> that directly contains a <see cref="TimeoutException"/>, or an
    /// <see cref="System.Net.Http.HttpRequestException"/> if the request failed with one while the timeout ended.
    /// <c>HttpClient</c> can also throw the second combination when other code cancels or disposes it during the
    /// query.</para>
    /// <para>After a timeout of the operating system, <see cref="Exception.InnerException"/> is an
    /// <see cref="System.Net.Http.HttpRequestException"/> whose innermost exception is a
    /// <see cref="System.Net.Sockets.SocketException"/>. Its code can be
    /// <see cref="System.Net.Sockets.SocketError.TimedOut"/>, but also another one that does not show the timeout. For
    /// example, if the host has several addresses, the exception has only the error of the last one that was tried. On
    /// Linux, a DNS server that does not answer can give <see cref="System.Net.Sockets.SocketError.TryAgain"/>, and a
    /// gateway that does not answer can give <see cref="System.Net.Sockets.SocketError.HostUnreachable"/>. A handler of
    /// the client factory can report these timeouts and its own with another type of exception.</para>
    /// </remarks>
    public class ProxyCheckException : Exception
    {
        /// <summary>
        /// Creates the exception with a message
        /// </summary>
        /// <param name="message">Description of the error</param>
        public ProxyCheckException(string message) : base(message)
        {
        }

        /// <summary>
        /// Creates the exception with a message and the exception that caused it
        /// </summary>
        /// <param name="message">Description of the error</param>
        /// <param name="innerException">The exception that caused this one</param>
        public ProxyCheckException(string message, Exception innerException) : base(message, innerException)
        {
        }

        /// <summary>
        /// The status that the API reported, <see cref="StatusResult.Denied"/> or <see cref="StatusResult.Error"/>, or
        /// null when no answer arrived or the answer has no known status
        /// </summary>
        public StatusResult? Status { get; init; }

        /// <summary>
        /// The HTTP status code of the answer, or null when no answer arrived
        /// </summary>
        public HttpStatusCode? StatusCode { get; init; }

        /// <summary>
        /// The message of the API about the query, or null when no message arrived
        /// </summary>
        public string? ApiMessage { get; init; }
    }
}
