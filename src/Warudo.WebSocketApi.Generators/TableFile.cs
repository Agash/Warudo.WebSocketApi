namespace Warudo.WebSocketApi.Generators;

/// <summary>A table to generate from.</summary>
/// <param name="Path">Its path.</param>
/// <param name="Text">What it says.</param>
/// <param name="Side">The side the project is on, <c>Server</c> or <c>Client</c>.</param>
internal sealed record TableFile(string Path, string Text, string Side);
