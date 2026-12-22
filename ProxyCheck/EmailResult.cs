using System;
using System.Collections.Generic;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// The result for one email address
    /// </summary>
    public sealed class EmailResult
    {
        private readonly JsonElement _element;

        internal EmailResult(JsonElement element)
        {
            _element = element;

            var json = new JsonSection(element);
            Error = json.TakeError("error");

            // A failed check must not look like a clean address.
            if (Error == null)
            {
                Detections = json.TakeSection("detections", e => new EmailDetections(e));
            }

            UnknownValues = json.TakeUnknownValues();
        }

        /// <summary>
        /// Why there is no result for the address, or null. The text is from the API, or from the library when the API sent no
        /// entry for the address. An error in another form than text is given as its JSON text. With an error,
        /// <see cref="Detections"/> is null and stays readable in <see cref="UnknownValues"/>
        /// </summary>
        public string? Error { get; }

        /// <summary>
        /// What the API detected for the address. Null means that the address was not checked, also when <see cref="Error"/>
        /// is null. Do not treat it as a clean address
        /// </summary>
        public EmailDetections? Detections { get; }

        /// <summary>
        /// Whether the address belongs to a provider of disposable email addresses, or null when this is not known
        /// </summary>
        /// <remarks>
        /// The same value as <see cref="EmailDetections.Disposable"/>. A condition needs <c>== true</c>
        /// </remarks>
        public bool? IsDisposable => Detections?.Disposable;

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
        /// <param name="json">The JSON object of one email address</param>
        /// <returns>The result with the same values</returns>
        /// <exception cref="ArgumentNullException">The text is null</exception>
        /// <exception cref="JsonException">The text is not a JSON object, or it contains invalid characters</exception>
        public static EmailResult FromJson(string json) => JsonSection.Parse(json, e => new EmailResult(e));
    }
}
