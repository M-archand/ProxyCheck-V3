using System;
using JetBrains.Annotations;

namespace ProxyCheck
{
    /// <summary>
    /// Thrown when no response arrives, the response can't be read, or the cache provider fails to store a result
    /// </summary>
    /// <remarks>
    /// A query that the API denies or fails does not throw, see <see cref="ProxyCheckResult.Status"/>.
    /// </remarks>
    [PublicAPI]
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
    }
}