#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi;

/// <summary>An event to send to clients. <see cref="WarudoEvents"/> makes them.</summary>
public sealed class RpcNotification
{
    internal RpcNotification(string name, JObject data)
    {
        Name = name;
        Frame = new JObject
        {
            ["jsonrpc"] = "2.0",
            ["method"] = "event",
            ["params"] = new JObject { ["name"] = name, ["data"] = data },
        }.ToString(Formatting.None);
    }

    /// <summary>Gets the event's name.</summary>
    public string Name { get; }

    /// <summary>Gets the message to send.</summary>
    public string Frame { get; }
}
