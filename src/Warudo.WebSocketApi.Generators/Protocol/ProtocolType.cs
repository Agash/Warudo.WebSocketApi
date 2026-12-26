namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>The type of a parameter, a field or a result.</summary>
/// <param name="Element">The type's name, or that of its elements when it is a list.</param>
/// <param name="IsList">Whether it is a list.</param>
/// <param name="IsOptional">Whether it may be missing.</param>
internal sealed record ProtocolType(string Element, bool IsList, bool IsOptional)
{
    public static ProtocolType Parse(string text)
    {
        bool optional = text.EndsWith("?", StringComparison.Ordinal);
        string type = optional ? text.Substring(0, text.Length - 1) : text;
        bool list = type.EndsWith("[]", StringComparison.Ordinal);
        return new(list ? type.Substring(0, type.Length - 2) : type, list, optional);
    }
}
