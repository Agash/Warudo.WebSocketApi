namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>A port of a type, or a value of an enum.</summary>
/// <param name="Section">What it is, such as <c>input</c>.</param>
/// <param name="Key">Its key in Warudo.</param>
/// <param name="Type">Its type in the table's notation, an enum value's number, or empty.</param>
/// <param name="Label">What Warudo's editor calls it, or empty.</param>
/// <param name="Name">Its name in C#.</param>
internal sealed record WarudoPort(
    string Section,
    string Key,
    string Type,
    string Label,
    string Name
)
{
    /// <summary>Gets the label for a description, when it says more than the key.</summary>
    public string Called =>
        Label.Length == 0
        || Label.Replace(" ", string.Empty).Equals(Key, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : $" ({Label})";
}
