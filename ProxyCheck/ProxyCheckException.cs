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
    /// <para>After a timeout of <c>HttpClient</c>, <see cref="Exception.InnerException"/> is a
    /// <see cref="TimeoutException"/> or directly contains one. After a timeout of the operating system, it is an
    /// <see cref="System.Net.Http.HttpRequestException"/> whose innermost exception is a
    /// <see cref="System.Net.Sockets.SocketException"/> with the code
    /// <see cref="System.Net.Sockets.SocketError.TimedOut"/>. A handler of the client factory can report its own timeout
    /// with another type of exception.</para>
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
