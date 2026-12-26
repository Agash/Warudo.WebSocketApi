using System.Text.Json;
using System.Text.Json.Nodes;
using Warudo.Client.Internal;

namespace Warudo.Client.Values;

/// <summary>
/// The form Warudo gives structured data: an object with the data inputs by key, each of them an object whose
/// <c>value</c> is a string with the JSON of the value.
/// </summary>
internal sealed class StructuredData
{
    private readonly JsonElement _inputs;
    private readonly JsonObject _written = [];

    /// <summary>Initializes a new instance of the <see cref="StructuredData"/> class to write.</summary>
    public StructuredData() { }

    /// <summary>Initializes a new instance of the <see cref="StructuredData"/> class to read.</summary>
    /// <param name="json">The structured data.</param>
    public StructuredData(JsonElement json) =>
        _inputs = Wire.Required(json, "dataInputs", Wire.ReadJson);

    public T? Read<T>(string key, WarudoValueType<T> type)
        where T : class => Find(key) is { } value ? type.Read(value) : null;

    public T? ReadValue<T>(string key, WarudoValueType<T> type)
        where T : struct => Find(key) is { } value ? type.Read(value) : null;

    public void Write<T>(string key, WarudoValueType<T> type, T? value)
        where T : class
    {
        if (value is not null)
        {
            Add(key, type.Write(value));
        }
    }

    public void WriteValue<T>(string key, WarudoValueType<T> type, T? value)
        where T : struct
    {
        if (value is { } set)
        {
            Add(key, type.Write(set));
        }
    }

    public JsonNode ToJson() => new JsonObject { ["dataInputs"] = _written };

    private JsonElement? Find(string key) =>
        _inputs.TryGetProperty(key, out JsonElement input)
        && Wire.Optional(input, "value", Wire.ReadText) is { } text
            ? JsonElement.Parse(text)
            : null;

    private void Add(string key, JsonNode? value) =>
        _written[key] = new JsonObject { ["value"] = value?.ToJsonString() };
}
