using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The network that an IP address belongs to
    /// </summary>
    public sealed class NetworkInfo
    {
        internal NetworkInfo(JsonElement element)
        {
            var json = new JsonSection(element);
            Asn = json.TakeString("asn");
            Range = json.TakeString("range");
            Hostname = json.TakeString("hostname");
            Provider = json.TakeString("provider");
            Organisation = json.TakeString("organisation");
            Type = json.TakeString("type");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// The number of the autonomous system, such as <c>AS15169</c>
        /// </summary>
        public string? Asn { get; }

        /// <summary>
        /// The address range as the API sent it
        /// </summary>
        /// <remarks>
        /// This is not always a valid CIDR block, so do not rely on parsing it as one
        /// </remarks>
        public string? Range { get; }

        /// <summary>
        /// The host name of the IP address
        /// </summary>
        public string? Hostname { get; }

        /// <summary>
        /// The provider of the network
        /// </summary>
        public string? Provider { get; }

        /// <summary>
        /// The organisation that uses the address range
        /// </summary>
        public string? Organisation { get; }

        /// <summary>
        /// The type of the network as the API sent it
        /// </summary>
        /// <remarks>
        /// <see cref="NetworkTypes"/> has the known values. The API can send others
        /// </remarks>
        public string? Type { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
