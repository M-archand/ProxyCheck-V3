using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The result for one IP address
    /// </summary>
    public sealed class IpResult
    {
        private readonly JsonElement _element;

        internal IpResult(JsonElement element)
        {
            _element = element;

            var json = new JsonSection(element);
            Error = json.TakeError("error");

            // A failed check must not look like a clean address.
            if (Error == null)
            {
                Network = json.TakeSection("network", e => new NetworkInfo(e));
                Location = json.TakeSection("location", e => new LocationInfo(e));
                DeviceEstimate = json.TakeSection("device_estimate", e => new DeviceEstimate(e));
                Detections = json.TakeSection("detections", e => new IpDetections(e));
                DetectionHistory = json.TakeSection("detection_history", e => new DetectionHistory(e));
                AttackHistory = json.TakeCounts("attack_history");
                Operator = json.TakeSection("operator", e => new OperatorInfo(e));
                LastUpdated = json.TakeDateTimeOffset("last_updated");
            }

            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Why there is no result for the address, or null. The text is from the API, or from the library when the API sent no
        /// entry for the address. An error in another form than text is given as its JSON text. With an error, all other values
        /// of the entry are null and stay readable in <see cref="UnknownValues"/>
        /// </summary>
        public string? Error { get; }

        /// <summary>
        /// The network that the address belongs to
        /// </summary>
        public NetworkInfo? Network { get; }

        /// <summary>
        /// Where the address is located
        /// </summary>
        public LocationInfo? Location { get; }

        /// <summary>
        /// How many devices the API estimates behind the address
        /// </summary>
        public DeviceEstimate? DeviceEstimate { get; }

        /// <summary>
        /// What the API detected for the address. Null means that the address was not checked, also when <see cref="Error"/>
        /// is null. Do not treat it as a clean address
        /// </summary>
        public IpDetections? Detections { get; }

        /// <summary>
        /// When the detection of the address expires or expired, or null when the API sent nothing about it
        /// </summary>
        public DetectionHistory? DetectionHistory { get; }

        /// <summary>
        /// How often each kind of attack came from the address, by the name of the API such as <c>login_attempt</c>
        /// </summary>
        /// <remarks>
        /// When a count is not a whole number, it is missing here, and <see cref="UnknownValues"/> has the whole original
        /// object under <c>attack_history</c>
        /// </remarks>
        public IReadOnlyDictionary<string, long>? AttackHistory { get; }

        /// <summary>
        /// The operator of the proxy or VPN service behind the address, or null when none is known
        /// </summary>
        public OperatorInfo? Operator { get; }

        /// <summary>
        /// When the API last updated the data of the address
        /// </summary>
        public DateTimeOffset? LastUpdated { get; }

        /// <summary>
        /// Values of this entry that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }

        /// <summary>
        /// Returns the entry as the JSON text that the API sent, including unknown values
        /// </summary>
        /// <returns>Text that <see cref="FromJson"/> can read</returns>
        public string ToJson() => _element.GetRawText();

        /// <summary>
        /// Creates a result from the text of <see cref="ToJson"/>
        /// </summary>
        /// <param name="json">The JSON object of one IP address</param>
        /// <returns>The result with the same values</returns>
        /// <exception cref="ArgumentNullException">The text is null</exception>
        /// <exception cref="JsonException">The text is not a JSON object, or it contains invalid characters</exception>
        public static IpResult FromJson(string json) => JsonSection.Parse(json, e => new IpResult(e));
    }
}
