using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProxyCheck
{
    [JsonSerializable(typeof(Dictionary<string, JsonElement>))]
    [JsonSerializable(typeof(JsonElement))]
    internal partial class ProxyJsonContext : JsonSerializerContext
    {
    }
}
