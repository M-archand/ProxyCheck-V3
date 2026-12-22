using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// What the API detected for an email address
    /// </summary>
    /// <remarks>
    /// A value is null when the API did not send it, so a condition needs <c>== true</c>
    /// </remarks>
    public sealed class EmailDetections
    {
        internal EmailDetections(JsonElement element)
        {
            var json = new JsonSection(element);
            Disposable = json.TakeBoolean("disposable");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Whether the address belongs to a provider of disposable email addresses
        /// </summary>
        public bool? Disposable { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
