using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace NzbDrone.Core.GameMetadata
{
    // Tolerant accessors for loosely-typed third-party JSON (numbers sent as strings, missing objects, etc.).
    internal static class JsonElementExtensions
    {
        public static JsonElement? Prop(this JsonElement element, string name)
        {
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null)
            {
                return value;
            }

            return null;
        }

        public static JsonElement? Prop(this JsonElement? element, string name)
        {
            return element?.Prop(name);
        }

        public static string Str(this JsonElement? element)
        {
            if (element == null)
            {
                return null;
            }

            return element.Value.ValueKind switch
            {
                JsonValueKind.String => element.Value.GetString(),
                JsonValueKind.Number => element.Value.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            };
        }

        public static string Str(this JsonElement element, string name)
        {
            return element.Prop(name).Str();
        }

        public static string Str(this JsonElement? element, string name)
        {
            return element.Prop(name).Str();
        }

        public static IEnumerable<JsonElement> Items(this JsonElement? element)
        {
            if (element == null)
            {
                return Enumerable.Empty<JsonElement>();
            }

            return element.Value.ValueKind switch
            {
                JsonValueKind.Array => element.Value.EnumerateArray().ToList(),
                JsonValueKind.Object => element.Value.EnumerateObject().Select(p => p.Value).ToList(),
                _ => Enumerable.Empty<JsonElement>()
            };
        }
    }
}
