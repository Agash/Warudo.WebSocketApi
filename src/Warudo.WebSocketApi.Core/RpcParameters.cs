#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi;

/// <summary>Reads the named parameters of a request.</summary>
public static class RpcParameters
{
    /// <summary>Reads a parameter that has to be given.</summary>
    /// <typeparam name="T">Its type.</typeparam>
    /// <param name="parameters">The parameters.</param>
    /// <param name="name">Its name.</param>
    /// <returns>Its value.</returns>
    public static T Required<T>(JObject? parameters, string name)
    {
        JToken? token = parameters?[name];

        // For a parameter of any JSON a null is a value like the others.
        return token is null || (token.Type is JTokenType.Null && typeof(T) != typeof(JToken))
            ? throw RpcException.InvalidParameters($"The parameter '{name}' is missing.")
            : Read<T>(token, name);
    }

    /// <summary>Reads a parameter that may be missing, of a type that has a null.</summary>
    /// <typeparam name="T">Its type.</typeparam>
    /// <param name="parameters">The parameters.</param>
    /// <param name="name">Its name.</param>
    /// <returns>Its value, or null.</returns>
    public static T? Optional<T>(JObject? parameters, string name)
        where T : class =>
        parameters?[name] is { Type: not JTokenType.Null } token ? Read<T>(token, name) : null;

    /// <summary>Reads a parameter that may be missing, of a value type.</summary>
    /// <typeparam name="T">Its type.</typeparam>
    /// <param name="parameters">The parameters.</param>
    /// <param name="name">Its name.</param>
    /// <returns>Its value, or null.</returns>
    public static T? OptionalValue<T>(JObject? parameters, string name)
        where T : struct =>
        parameters?[name] is { Type: not JTokenType.Null } token ? Read<T>(token, name) : null;

    private static T Read<T>(JToken token, string name)
    {
        try
        {
            return token is T json
                ? json
                : token.ToObject<T>()
                    ?? throw RpcException.InvalidParameters($"The parameter '{name}' is null.");
        }
        catch (Exception ex)
            when (ex
                    is JsonException
                        or FormatException
                        or InvalidCastException
                        or ArgumentException
                        or OverflowException
            )
        {
            throw RpcException.InvalidParameters(
                $"The parameter '{name}' is not {TypeName<T>()}: {ex.Message}"
            );
        }
    }

    // Warudo's sandbox for mods blocks System.Reflection, which Type.Name is part of.
    private static string TypeName<T>() =>
        default(T) switch
        {
            int => "a whole number",
            double => "a number",
            bool => "true or false",
            Guid => "an id",
            _ when typeof(T) == typeof(string) => "a text",
            _ when typeof(T) == typeof(JObject) => "an object",
            _ => "a list of the right type",
        };
}
