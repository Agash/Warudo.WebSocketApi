using System.Text.Json;
using System.Text.Json.Nodes;

namespace Warudo.Client.Values;

/// <summary>How a value is read from Warudo's serialized form and written in it.</summary>
/// <typeparam name="T">The value.</typeparam>
/// <param name="read">Reads it. It is never given a null.</param>
/// <param name="write">Writes it.</param>
/// <param name="none">What a null is.</param>
public sealed class WarudoValueType<T>(Func<JsonElement, T> read, Func<T, JsonNode?> write, T none)
{
    /// <summary>Reads a value.</summary>
    /// <param name="json">Its serialized form.</param>
    /// <returns>The value.</returns>
    public T Read(JsonElement json) =>
        json.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? none : read(json);

    /// <summary>Writes a value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Its serialized form.</returns>
    public JsonNode? Write(T value) => write(value);
}
