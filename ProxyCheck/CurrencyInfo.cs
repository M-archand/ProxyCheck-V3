using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The currency at the location of an IP address
    /// </summary>
    public sealed class CurrencyInfo
    {
        internal CurrencyInfo(JsonElement element)
        {
            var json = new JsonSection(element);
            Name = json.TakeString("name");
            Code = json.TakeString("code");
            Symbol = json.TakeString("symbol");
            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// The name of the currency, such as <c>Pound</c>
        /// </summary>
        public string? Name { get; }

        /// <summary>
        /// The code of the currency, such as <c>GBP</c>
        /// </summary>
        public string? Code { get; }

        /// <summary>
        /// The symbol of the currency
        /// </summary>
        public string? Symbol { get; }

        /// <summary>
        /// Values of this section that no other property holds, by their key in the answer of the API
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> UnknownValues { get; }
    }
}
