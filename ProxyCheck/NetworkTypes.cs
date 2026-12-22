namespace ProxyCheck
{
    /// <summary>
    /// Known values of <see cref="NetworkInfo.Type"/>. The API can send others
    /// </summary>
    public static class NetworkTypes
    {
        /// <summary>
        /// Residential network
        /// </summary>
        public const string Residential = "Residential";

        /// <summary>
        /// Business network
        /// </summary>
        public const string Business = "Business";

        /// <summary>
        /// Wireless network, such as a mobile network
        /// </summary>
        public const string Wireless = "Wireless";

        /// <summary>
        /// Network of a hosting provider
        /// </summary>
        public const string Hosting = "Hosting";
    }
}
