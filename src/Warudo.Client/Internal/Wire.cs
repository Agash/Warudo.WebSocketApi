using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Warudo.Client.Values;

namespace Warudo.Client.Internal;

/// <summary>Reads and writes the types of the protocol. What has another form throws.</summary>
internal static class Wire
{
    public static T Required<T>(JsonElement json, string name, Func<JsonElement, T> read) =>
        json.TryGetProperty(name, out JsonElement value)
            ? read(value)
            : throw new JsonException($"'{name}' is missing.");

    public static T? Optional<T>(JsonElement json, string name, Func<JsonElement, T> read)
        where T : class =>
        json.TryGetProperty(name, out JsonElement value)
        && value.ValueKind is not JsonValueKind.Null
            ? read(value)
            : null;

    public static T? OptionalValue<T>(JsonElement json, string name, Func<JsonElement, T> read)
        where T : struct =>
        json.TryGetProperty(name, out JsonElement value)
        && value.ValueKind is not JsonValueKind.Null
            ? read(value)
            : null;

    public static ImmutableArray<T> RequiredList<T>(
        JsonElement json,
        string name,
        Func<JsonElement, T> read
    ) => Required(json, name, value => ReadList(value, read));

    public static ImmutableArray<T> ReadList<T>(JsonElement json, Func<JsonElement, T> read) =>
        [.. json.EnumerateArray().Select(read)];

    public static string ReadText(JsonElement json) =>
        json.GetString() ?? throw new JsonException("A text is null.");

    public static int ReadInteger(JsonElement json) => json.GetInt32();

    public static long ReadLongInteger(JsonElement json) => json.GetInt64();

    // Warudo writes what JSON has no number for, such as NaN, as a string.
    public static double ReadNumber(JsonElement json) =>
        json.ValueKind is JsonValueKind.String
            ? double.Parse(ReadText(json), CultureInfo.InvariantCulture)
            : json.GetDouble();

    public static bool ReadBoolean(JsonElement json) => json.GetBoolean();

    public static Guid ReadId(JsonElement json) => json.GetGuid();

    public static DateTimeOffset ReadTime(JsonElement json) =>
        DateTimeOffset.FromUnixTimeMilliseconds(json.GetInt64());

    public static JsonElement ReadJson(JsonElement json) => json;

    public static JsonObject ReadObject(JsonElement json) =>
        JsonObject.Create(json) ?? throw new JsonException("An object is null.");

    public static JsonNode WriteText(string value) => JsonValue.Create(value);

    public static JsonNode WriteInteger(int value) => JsonValue.Create(value);

    public static JsonNode WriteNumber(double value) => JsonValue.Create(value);

    public static JsonNode WriteBoolean(bool value) => JsonValue.Create(value);

    public static JsonNode WriteId(Guid value) => JsonValue.Create(value);

    public static JsonNode WriteColor(WarudoColor value) =>
        new JsonArray(value.R, value.G, value.B, value.A);

    public static JsonNode WriteVector(Vector4 value) =>
        new JsonArray(value.X, value.Y, value.Z, value.W);

    // The caller keeps its node: one that has a parent cannot be put into another.
    public static JsonNode? WriteJson(JsonNode? value) => value?.DeepClone();

    public static JsonNode WriteObject(JsonObject value) => value.DeepClone();

    public static JsonArray WriteList<T>(IEnumerable<T> values, Func<T, JsonNode?> write) =>
        [.. values.Select(write)];
}
