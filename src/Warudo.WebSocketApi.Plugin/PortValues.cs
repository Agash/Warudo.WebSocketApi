#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Warudo.Core;
using Warudo.Core.Data;
using Warudo.Core.Graphs;

namespace Warudo.WebSocketApi;

/// <summary>
/// The values of ports as JSON, in the form Warudo saves them. Warudo saves nothing for the types it calls references,
/// such as a dictionary with the weights of blend shapes; those are JSON as Newtonsoft.Json writes it.
/// </summary>
internal static class PortValues
{
    public static JToken Read(DataInputPort port) => Read(port.Type, port.Getter());

    public static JToken Read(DataOutputPort port) => Read(port.Type, port.ComputedValue());

    public static void Write(Entity entity, DataInputPort port, JToken value)
    {
        try
        {
            if (port.Type.GetKind() == TypeKind.Reference)
            {
                port.SetValue(value.ToObject(port.Type));
            }
            else
            {
                port.SetSerializedValue(
                    value.ToString(Formatting.None),
                    Context.OpenedScene,
                    entity.StructuredDataParent
                );
            }
        }
        catch (Exception ex)
        {
            throw RpcException.InvalidParameters(
                $"The data input '{port.Key}' does not take this value: {ex.Message}"
            );
        }
    }

    /// <summary>Sets several data inputs by key.</summary>
    public static void WriteAll(Entity entity, JObject? values)
    {
        foreach (KeyValuePair<string, JToken?> input in values ?? [])
        {
            Write(
                entity,
                SceneObjects.Input(entity, input.Key),
                input.Value ?? JValue.CreateNull()
            );
        }
    }

    private static JToken Read(Type type, object? value)
    {
        if (value is null)
        {
            return JValue.CreateNull();
        }

        if (type.GetKind() != TypeKind.Reference)
        {
            return DataInputPort.Serialize(type, value) is { } text
                ? RpcJson.Parse(text)
                : JValue.CreateNull();
        }

        // Unity's objects refer to half of the scene; their name is what an application can use.
        if (value is UnityEngine.Object unity)
        {
            return unity.IsGone() ? JValue.CreateNull() : new JValue(unity.name);
        }

        try
        {
            return JToken.FromObject(value);
        }
        catch (JsonException)
        {
            // Deliberately not logged: the value has no form in JSON, and its text is the answer.
            return new JValue(value.ToString());
        }
    }
}
