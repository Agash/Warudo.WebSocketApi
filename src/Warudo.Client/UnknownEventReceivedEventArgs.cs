using System.Text.Json;

namespace Warudo.Client;

/// <summary>The plugin sent an event this library does not know.</summary>
/// <param name="name">The event's name.</param>
/// <param name="data">Its data.</param>
public sealed class UnknownEventReceivedEventArgs(string name, JsonElement data) : EventArgs
{
    /// <summary>Gets the event's name.</summary>
    public string Name { get; } = name;

    /// <summary>Gets its data, as the plugin sent it.</summary>
    public JsonElement Data { get; } = data;
}
