#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi;

/// <summary>Gives an exported asset or blueprint new ids, so that it can be added beside the one it came from.</summary>
internal static class ExportedIds
{
    public static JObject Renew(JObject exported)
    {
        string text = exported.ToString(Newtonsoft.Json.Formatting.None);
        IEnumerable<string> ids = exported
            .DescendantsAndSelf()
            .OfType<JProperty>()
            .Where(static p => p.Name == "id" && p.Value.Type == JTokenType.String)
            .Select(static p => p.Value.ToString())
            .Where(static id => Guid.TryParse(id, out _))
            .Distinct(StringComparer.Ordinal);

        // The ids are also inside texts: Warudo keeps the values of data inputs as JSON in a string.
        foreach (string id in ids)
        {
            text = text.Replace(id, Guid.NewGuid().ToString(), StringComparison.Ordinal);
        }

        return (JObject)RpcJson.Parse(text);
    }
}
