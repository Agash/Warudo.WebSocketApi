namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>What the client has for a port's type: the type in C#, and the value type that reads and writes it.</summary>
internal sealed record PortValue(string Type, string ValueType, bool IsValueType)
{
    private const string Values = "global::Warudo.Client.Values";

    public static PortValue Of(string type)
    {
        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            PortValue element = Of(type.Substring(0, type.Length - 2));
            return new(
                $"global::System.Collections.Immutable.ImmutableArray<{element.Type}>",
                $"{Values}.WarudoValues.ListOf({element.ValueType})",
                IsValueType: true
            );
        }

        string[] parts = type.Split(':');
        return parts[0] switch
        {
            "bool" => new("bool", Common("Boolean"), IsValueType: true),
            "int" => new("int", Common("WholeNumber"), IsValueType: true),
            "long" => new("long", Common("LargeWholeNumber"), IsValueType: true),
            "number" => new("double", Common("Number"), IsValueType: true),
            "string" => new("string", Common("Text"), IsValueType: false),
            "vector2" => new(
                "global::System.Numerics.Vector2",
                Common("Vector2"),
                IsValueType: true
            ),
            "vector3" => new(
                "global::System.Numerics.Vector3",
                Common("Vector3"),
                IsValueType: true
            ),
            "vector4" => new(
                "global::System.Numerics.Vector4",
                Common("Vector4"),
                IsValueType: true
            ),
            "quaternion" => new(
                "global::System.Numerics.Quaternion",
                Common("Quaternion"),
                IsValueType: true
            ),
            "color" => new($"{Values}.WarudoColor", Common("Color"), IsValueType: true),
            "asset" => new($"{Values}.AssetReference", Common("Asset"), IsValueType: true),
            "enum" => new(
                $"{Values}.{parts[1]}",
                $"{Values}.WarudoValues.EnumOf<{Values}.{parts[1]}>()",
                IsValueType: true
            ),
            "data" => new(
                $"{Values}.{parts[1]}",
                $"{Values}.{parts[1]}.ValueType",
                IsValueType: false
            ),
            "numbers" => new(
                "global::System.Collections.Immutable.ImmutableDictionary<string, double>",
                Common("Numbers"),
                IsValueType: false
            ),
            _ => new("global::System.Text.Json.JsonElement", Common("Json"), IsValueType: true),
        };
    }

    private static string Common(string name) => $"{Values}.WarudoValues.{name}";
}
