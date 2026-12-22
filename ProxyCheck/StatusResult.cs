namespace ProxyCheck
{
    /// <summary>
    /// Status of a query
    /// </summary>
    /// <remarks>
    /// A returned result has only <see cref="OK"/> or <see cref="Warning"/>. <see cref="Denied"/> and <see cref="Error"/>
    /// appear only in <see cref="ProxyCheckException.Status"/>.
    /// </remarks>
    public enum StatusResult
    {
        /// <summary>
        /// The query succeeded, only in <see cref="ProxyCheckResult.Status"/>
        /// </summary>
        OK,

        /// <summary>
        /// The query succeeded, but the API returned a warning message, only in <see cref="ProxyCheckResult.Status"/>
        /// </summary>
        Warning,

        /// <summary>
        /// The API denied the query, only in <see cref="ProxyCheckException.Status"/>
        /// </summary>
        Denied,

        /// <summary>
        /// The API reported an error, only in <see cref="ProxyCheckException.Status"/>
        /// </summary>
        Error,
    }
}
