using JetBrains.Annotations;

namespace ProxyCheck
{
    /// <summary>
    /// Status of a query
    /// </summary>
    [PublicAPI]
    public enum StatusResult
    {
        /// <summary>
        /// The query succeeded
        /// </summary>
        OK,

        /// <summary>
        /// The query succeeded, but the API returned a warning message
        /// </summary>
        Warning,

        /// <summary>
        /// The API denied the query
        /// </summary>
        Denied,

        /// <summary>
        /// The query failed
        /// </summary>
        Error,
    }
}