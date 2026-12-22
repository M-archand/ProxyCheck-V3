using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// Earlier detections of an IP address
    /// </summary>
    public sealed class DetectionHistory
    {
        internal DetectionHistory(JsonElement element)
        {
            var json = new JsonSection(element);
            Delisted = json.TakeBoolean("delisted");
            DelistDateTime = json.TakeDateTimeOffset("delist_datetime");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Whether the detection has expired
        /// </summary>
        public bool? Delisted { get; }

        /// <summary>
        /// When the detection expires or expired
        /// </summary>
        public DateTimeOffset? DelistDateTime { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
