namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>A parameter of a method, a field of a record or an event, or a value of an enum, which has no type.</summary>
internal sealed record ProtocolField(ProtocolType? Type, string Name, string Summary)
{
    /// <summary>Gets the type of a parameter or a field.</summary>
    public ProtocolType ValueType =>
        Type ?? throw new InvalidOperationException($"'{Name}' is a value of an enum.");

    /// <summary>Gets the name as a C# property has it.</summary>
    public string Pascal => char.ToUpperInvariant(Name[0]) + Name.Substring(1);
}
