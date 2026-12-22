using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json;

namespace ProxyCheck
{
    /// <summary>
    /// Reads the known keys of one JSON object. A key that was read with the expected type, or that is null,
    /// is taken out. What is left at the end are the unknown values of the section.
    /// </summary>
    internal sealed class JsonSection
    {
        private readonly Dictionary<string, JsonElement> _values;

        public JsonSection(Dictionary<string, JsonElement> values)
        {
            _values = values;
        }

        public JsonSection(JsonElement element)
        {
            _values = new Dictionary<string, JsonElement>();
            foreach (var property in element.EnumerateObject())
                _values[property.Name] = property.Value;
        }

        /// <summary>
        /// Creates a result from the text of one entry. The element has its own memory and needs no disposal
        /// </summary>
        public static T Parse<T>(string json, Func<JsonElement, T> create)
        {
            try
            {
                var element = JsonSerializer.Deserialize(json, ProxyJsonContext.Default.JsonElement);
                if (element.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Expected a JSON object.");

                return create(element);
            }
            catch (Exception e) when (e is InvalidOperationException or (ArgumentException and not ArgumentNullException))
            {
                // A key has an escape such as \ud800, or the text itself has such a character.
                throw new JsonException("The JSON text contains invalid characters.", e);
            }
        }

        /// <summary>
        /// Call this last, after every known key was read
        /// </summary>
        public IReadOnlyDictionary<string, JsonElement> TakeUnknownValues()
            => _values.Count == 0 ? ReadOnlyDictionary<string, JsonElement>.Empty : _values.AsReadOnly();

        public string? TakeString(string key)
            => TakeReference(key, element => element.ValueKind == JsonValueKind.String ? ReadText(element) : null);

        /// <summary>
        /// Unlike <see cref="TakeString"/>, returns an error in another form than text as its JSON text, so that no error
        /// is overlooked
        /// </summary>
        public string? TakeError(string key)
            => TakeReference(key, element => element.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.String => ReadText(element) ?? element.GetRawText(),
                _ => element.GetRawText()
            });

        public bool? TakeBoolean(string key)
            => TakeValue<bool>(key, element => element.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            });

        public int? TakeInt32(string key)
            => TakeValue<int>(key, element =>
                element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value) ? value : null);

        public long? TakeInt64(string key)
            => TakeValue(key, ReadInt64);

        // A number that is too large for a double reads as infinity, not as a failure.
        public double? TakeDouble(string key)
            => TakeValue<double>(key, element =>
                element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var value) && double.IsFinite(value)
                    ? value
                    : null);

        // Text without an offset would be read in the time zone of this machine, so it does not count as a point in time.
        // ReadText comes first, because the date methods throw for an invalid escape.
        public DateTimeOffset? TakeDateTimeOffset(string key)
            => TakeValue<DateTimeOffset>(key, element =>
                element.ValueKind == JsonValueKind.String
                && ReadText(element) != null
                && element.TryGetDateTime(out var dateTime)
                && dateTime.Kind != DateTimeKind.Unspecified
                && element.TryGetDateTimeOffset(out var value)
                    ? value
                    : null);

        public IReadOnlyList<string>? TakeStrings(string key)
            => TakeReference(key, element =>
            {
                if (element.ValueKind != JsonValueKind.Array)
                    return null;

                var texts = new List<string>();
                foreach (var item in element.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String || ReadText(item) is not { } text)
                        return null;

                    texts.Add(text);
                }

                return texts.AsReadOnly();
            });

        public T? TakeSection<T>(string key, Func<JsonElement, T> create) where T : class
            => TakeReference(key, element => element.ValueKind == JsonValueKind.Object ? create(element) : null);

        /// <summary>
        /// Returns the entries that are whole numbers. If another entry exists, the original object stays unknown too.
        /// </summary>
        public IReadOnlyDictionary<string, long>? TakeCounts(string key)
        {
            if (!_values.TryGetValue(key, out var element))
                return null;

            if (element.ValueKind == JsonValueKind.Null)
            {
                _values.Remove(key);
                return null;
            }

            if (element.ValueKind != JsonValueKind.Object)
                return null;

            var counts = new Dictionary<string, long>();
            var complete = true;
            foreach (var property in element.EnumerateObject())
            {
                if (ReadInt64(property.Value) is { } count)
                    counts[property.Name] = count;
                else
                    complete = false;
            }

            if (complete)
                _values.Remove(key);

            return counts.AsReadOnly();
        }

        private T? TakeReference<T>(string key, Func<JsonElement, T?> read) where T : class
        {
            if (!_values.TryGetValue(key, out var element))
                return null;

            var value = read(element);
            if (value != null || element.ValueKind == JsonValueKind.Null)
                _values.Remove(key);

            return value;
        }

        private T? TakeValue<T>(string key, Func<JsonElement, T?> read) where T : struct
        {
            if (!_values.TryGetValue(key, out var element))
                return null;

            var value = read(element);
            if (value != null || element.ValueKind == JsonValueKind.Null)
                _values.Remove(key);

            return value;
        }

        private static long? ReadInt64(JsonElement element)
            => element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var value) ? value : null;

        private static string? ReadText(JsonElement element)
        {
            try
            {
                return element.GetString();
            }
            catch (InvalidOperationException)
            {
                // The text has an escape such as \ud800 that is no valid character.
                return null;
            }
        }
    }
}
