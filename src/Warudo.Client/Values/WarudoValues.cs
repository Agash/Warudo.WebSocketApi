using System.Collections.Immutable;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Warudo.Client.Internal;

namespace Warudo.Client.Values;

/// <summary>The value types of Warudo's data inputs and outputs. A null in Warudo reads as zero, empty or none.</summary>
public static class WarudoValues
{
    /// <summary>Gets the type of a switch.</summary>
    public static WarudoValueType<bool> Boolean { get; } =
        new(Wire.ReadBoolean, Wire.WriteBoolean, default);

    /// <summary>Gets the type of a whole number.</summary>
    public static WarudoValueType<int> WholeNumber { get; } =
        new(Wire.ReadInteger, Wire.WriteInteger, default);

    /// <summary>Gets the type of a large whole number.</summary>
    public static WarudoValueType<long> LargeWholeNumber { get; } =
        new(Wire.ReadLongInteger, static value => JsonValue.Create(value), default);

    /// <summary>Gets the type of a number.</summary>
    public static WarudoValueType<double> Number { get; } =
        new(Wire.ReadNumber, Wire.WriteNumber, default);

    /// <summary>Gets the type of a text.</summary>
    public static WarudoValueType<string> Text { get; } =
        new(Wire.ReadText, Wire.WriteText, string.Empty);

    /// <summary>Gets the type of a vector of two numbers.</summary>
    public static WarudoValueType<Vector2> Vector2 { get; } =
        new(
            static json => new(Part(json, "x"), Part(json, "y")),
            static value => new JsonObject { ["x"] = value.X, ["y"] = value.Y },
            default
        );

    /// <summary>Gets the type of a vector of three numbers, such as a position, or a rotation in degrees.</summary>
    public static WarudoValueType<Vector3> Vector3 { get; } =
        new(
            static json => new(Part(json, "x"), Part(json, "y"), Part(json, "z")),
            static value => new JsonObject
            {
                ["x"] = value.X,
                ["y"] = value.Y,
                ["z"] = value.Z,
            },
            default
        );

    /// <summary>Gets the type of a vector of four numbers.</summary>
    public static WarudoValueType<Vector4> Vector4 { get; } =
        new(
            static json => new(Part(json, "x"), Part(json, "y"), Part(json, "z"), Part(json, "w")),
            static value => Parts(value.X, value.Y, value.Z, value.W),
            default
        );

    /// <summary>Gets the type of a rotation as a quaternion.</summary>
    public static WarudoValueType<Quaternion> Quaternion { get; } =
        new(
            static json => new(Part(json, "x"), Part(json, "y"), Part(json, "z"), Part(json, "w")),
            static value => Parts(value.X, value.Y, value.Z, value.W),
            System.Numerics.Quaternion.Identity
        );

    /// <summary>Gets the type of a color.</summary>
    public static WarudoValueType<WarudoColor> Color { get; } =
        new(
            static json => new(Part(json, "r"), Part(json, "g"), Part(json, "b"), Part(json, "a")),
            static value => new JsonObject
            {
                ["r"] = value.R,
                ["g"] = value.G,
                ["b"] = value.B,
                ["a"] = value.A,
            },
            default
        );

    /// <summary>Gets the type of a reference to an asset.</summary>
    public static WarudoValueType<AssetReference> Asset { get; } =
        new(
            static json =>
                new(
                    Wire.Required(json, "id", Wire.ReadId),
                    Wire.Optional(json, "name", Wire.ReadText)
                ),
            static value =>
                value.IsNone ? null : new JsonObject { ["id"] = value.Id, ["name"] = value.Name },
            default
        );

    /// <summary>Gets the type of numbers by name, such as the weights of blend shapes.</summary>
    public static WarudoValueType<ImmutableDictionary<string, double>> Numbers { get; } =
        new(
            static json =>
                json.EnumerateObject()
                    .ToImmutableDictionary(
                        static number => number.Name,
                        static number => Wire.ReadNumber(number.Value),
                        StringComparer.Ordinal
                    ),
            static value =>
            {
                JsonObject numbers = [];
                foreach ((string name, double number) in value)
                {
                    numbers[name] = number;
                }

                return numbers;
            },
            []
        );

    /// <summary>Gets the type of a value this library has no type for.</summary>
    public static WarudoValueType<JsonElement> Json { get; } =
        new(
            Wire.ReadJson,
            static value =>
                value.ValueKind switch
                {
                    JsonValueKind.Object => JsonObject.Create(value),
                    JsonValueKind.Array => JsonArray.Create(value),
                    JsonValueKind.Undefined => null,
                    _ => JsonValue.Create(value),
                },
            default
        );

    /// <summary>Gets the type of an enum of Warudo.</summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <returns>The type.</returns>
    public static WarudoValueType<T> EnumOf<T>()
        where T : struct, Enum => EnumTypes<T>.Instance;

    /// <summary>Gets the type of a list.</summary>
    /// <typeparam name="T">Its elements.</typeparam>
    /// <param name="element">The type of its elements.</param>
    /// <returns>The type.</returns>
    public static WarudoValueType<ImmutableArray<T>> ListOf<T>(WarudoValueType<T> element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return new(
            json => Wire.ReadList(json, element.Read),
            value => Wire.WriteList(value.IsDefault ? [] : value, element.Write),
            []
        );
    }

    private static float Part(JsonElement json, string name) =>
        (float)Wire.Required(json, name, Wire.ReadNumber);

    private static JsonObject Parts(float x, float y, float z, float w) =>
        new()
        {
            ["x"] = x,
            ["y"] = y,
            ["z"] = z,
            ["w"] = w,
        };

    private static class EnumTypes<T>
        where T : struct, Enum
    {
        // Warudo writes an enum value as an object with its texts, and needs only the number back.
        public static readonly WarudoValueType<T> Instance = new(
            static json =>
                (T)Enum.ToObject(typeof(T), Wire.Required(json, "value", Wire.ReadLongInteger)),
            static value => new JsonObject
            {
                ["value"] = Convert.ToInt64(value, CultureInfo.InvariantCulture),
            },
            default
        );
    }
}
