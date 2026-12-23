using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// What the API detected for an IP address. A value is null when the API did not send it, which is not the same as
    /// false. A condition therefore needs <c>== true</c>, for example <c>result.Detections?.Vpn == true</c>
    /// </summary>
    public sealed class IpDetections
    {
        internal IpDetections(JsonElement element)
        {
            var json = new JsonSection(element);
            Proxy = json.TakeBoolean("proxy");
            Vpn = json.TakeBoolean("vpn");
            Compromised = json.TakeBoolean("compromised");
            Scraper = json.TakeBoolean("scraper");
            Tor = json.TakeBoolean("tor");
            Hosting = json.TakeBoolean("hosting");
            Anonymous = json.TakeBoolean("anonymous");
            Risk = json.TakeInt32("risk");
            Confidence = json.TakeInt32("confidence");
            FirstSeen = json.TakeDateTimeOffset("first_seen");
            LastSeen = json.TakeDateTimeOffset("last_seen");
            TimesSeen = json.TakeInt64("times_seen");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Whether the address is a proxy server
        /// </summary>
        public bool? Proxy { get; }

        /// <summary>
        /// Whether the address belongs to a VPN
        /// </summary>
        public bool? Vpn { get; }

        /// <summary>
        /// Whether the address belongs to a compromised device or network
        /// </summary>
        public bool? Compromised { get; }

        /// <summary>
        /// Whether the address is used for scraping
        /// </summary>
        public bool? Scraper { get; }

        /// <summary>
        /// Whether the address belongs to the Tor network
        /// </summary>
        public bool? Tor { get; }

        /// <summary>
        /// Whether the address belongs to a hosting provider
        /// </summary>
        public bool? Hosting { get; }

        /// <summary>
        /// Whether the address hides who uses it, for example as a proxy, a VPN or a part of the Tor network
        /// </summary>
        public bool? Anonymous { get; }

        /// <summary>
        /// The risk score, from 0 to 100
        /// </summary>
        public int? Risk { get; }

        /// <summary>
        /// How certain the API is about the detections, from 0 to 100
        /// </summary>
        public int? Confidence { get; }

        /// <summary>
        /// When the address was first detected
        /// </summary>
        public DateTimeOffset? FirstSeen { get; }

        /// <summary>
        /// When the address was last detected
        /// </summary>
        public DateTimeOffset? LastSeen { get; }

        /// <summary>
        /// How often the address was detected
        /// </summary>
        public long? TimesSeen { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
