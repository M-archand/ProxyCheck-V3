using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The operator of the proxy or VPN service behind an IP address
    /// </summary>
    public sealed class OperatorInfo
    {
        internal OperatorInfo(JsonElement element)
        {
            var json = new JsonSection(element);
            Name = json.TakeString("name");
            Url = json.TakeString("url");
            Anonymity = json.TakeString("anonymity");
            Popularity = json.TakeString("popularity");
            Services = json.TakeStrings("services");
            Protocols = json.TakeStrings("protocols");
            Policies = json.TakeSection("policies", e => new OperatorPolicies(e));
            AdditionalOperators = json.TakeStrings("additional_operators");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// The name of the operator
        /// </summary>
        public string? Name { get; }

        /// <summary>
        /// The website of the operator
        /// </summary>
        public string? Url { get; }

        /// <summary>
        /// How anonymous the service is, such as <c>high</c>
        /// </summary>
        public string? Anonymity { get; }

        /// <summary>
        /// How popular the service is, such as <c>medium</c>
        /// </summary>
        public string? Popularity { get; }

        /// <summary>
        /// The services of the operator, such as <c>datacenter_vpns</c>
        /// </summary>
        public IReadOnlyList<string>? Services { get; }

        /// <summary>
        /// The protocols of the service, such as <c>WireGuard</c>
        /// </summary>
        public IReadOnlyList<string>? Protocols { get; }

        /// <summary>
        /// The policies of the operator
        /// </summary>
        public OperatorPolicies? Policies { get; }

        /// <summary>
        /// Other operators that use the same IP address
        /// </summary>
        public IReadOnlyList<string>? AdditionalOperators { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
