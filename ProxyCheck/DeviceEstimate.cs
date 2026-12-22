using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// How many devices the API estimates behind an IP address
    /// </summary>
    public sealed class DeviceEstimate
    {
        internal DeviceEstimate(JsonElement element)
        {
            var json = new JsonSection(element);
            Address = json.TakeInt32("address");
            Subnet = json.TakeInt32("subnet");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// The estimated number of devices behind the IP address
        /// </summary>
        public int? Address { get; }

        /// <summary>
        /// The estimated number of devices in the subnet of the IP address
        /// </summary>
        public int? Subnet { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
