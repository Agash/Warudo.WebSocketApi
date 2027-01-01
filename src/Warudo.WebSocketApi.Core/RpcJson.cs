#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi;

/// <summary>Reads JSON without changing what it says.</summary>
public static class RpcJson
{
    // A text that looks like a date stays the text it is, and a client cannot exhaust the stack with nested lists.
    private static readonly JsonSerializerSettings _reading = new()
    {
        CheckAdditionalContent = true,
        DateParseHandling = DateParseHandling.None,
        MaxDepth = 64,
    };

    /// <summary>Reads a JSON value.</summary>
    /// <param name="text">The JSON.</param>
    /// <returns>The value.</returns>
    /// <exception cref="JsonException">The text is no JSON.</exception>
    public static JToken Parse(string text) =>
        JsonConvert.DeserializeObject<JToken>(text, _reading)
        ?? throw new JsonReaderException("There is no JSON value in it.");
}
