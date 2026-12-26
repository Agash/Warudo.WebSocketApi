namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>A line at the margin of the protocol's table with the fields below it.</summary>
/// <param name="Kind">What it declares, such as <c>method</c>.</param>
/// <param name="Name">Its name on the wire.</param>
/// <param name="Second">The word after the name: an error's code, a group's or an event's C# name.</param>
/// <param name="Result">What a method answers with, or null.</param>
/// <param name="Summary">Its description.</param>
internal sealed record ProtocolDeclaration(
    string Kind,
    string Name,
    string Second,
    ProtocolType? Result,
    string Summary
)
{
    public List<ProtocolField> Fields { get; } = [];

    /// <summary>Gets the part of a method's name before the dot.</summary>
    public string Group => Name.Substring(0, Math.Max(0, Name.IndexOf('.')));

    /// <summary>Gets the part of a method's name after the dot, as a C# name.</summary>
    public string Action =>
        char.ToUpperInvariant(Name[Group.Length + 1]) + Name.Substring(Group.Length + 2);
}
