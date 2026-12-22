using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The policies of the operator of a proxy or VPN service
    /// </summary>
    /// <remarks>
    /// A value is null when the API did not send it, so a condition needs <c>== true</c>
    /// </remarks>
    public sealed class OperatorPolicies
    {
        internal OperatorPolicies(JsonElement element)
        {
            var json = new JsonSection(element);
            AdFiltering = json.TakeBoolean("ad_filtering");
            FreeAccess = json.TakeBoolean("free_access");
            PaidAccess = json.TakeBoolean("paid_access");
            PortForwarding = json.TakeBoolean("port_forwarding");
            Logging = json.TakeBoolean("logging");
            AnonymousPayments = json.TakeBoolean("anonymous_payments");
            CryptoPayments = json.TakeBoolean("crypto_payments");
            TraceableOwnership = json.TakeBoolean("traceable_ownership");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Whether the service filters advertisements
        /// </summary>
        public bool? AdFiltering { get; }

        /// <summary>
        /// Whether the service has free access
        /// </summary>
        public bool? FreeAccess { get; }

        /// <summary>
        /// Whether the service has paid access
        /// </summary>
        public bool? PaidAccess { get; }

        /// <summary>
        /// Whether the service supports port forwarding
        /// </summary>
        public bool? PortForwarding { get; }

        /// <summary>
        /// Whether the operator keeps logs
        /// </summary>
        public bool? Logging { get; }

        /// <summary>
        /// Whether the operator accepts anonymous payments
        /// </summary>
        public bool? AnonymousPayments { get; }

        /// <summary>
        /// Whether the operator accepts cryptocurrencies
        /// </summary>
        public bool? CryptoPayments { get; }

        /// <summary>
        /// Whether the owner of the service can be traced
        /// </summary>
        public bool? TraceableOwnership { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
