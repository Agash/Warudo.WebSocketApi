using static Warudo.WebSocketApi.Generators.SourceWriter;

namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>Writes the class of an asset type.</summary>
internal static class AssetSource
{
    private const string Client = "global::Warudo.Client.WarudoClient";
    private const string Task = "global::System.Threading.Tasks.Task";
    private const string Cancellation = "global::System.Threading.CancellationToken";
    private const string List = "global::System.Collections.Immutable.ImmutableArray";

    public static string Class(WarudoType type)
    {
        SourceWriter s = new("Warudo.Client.Assets");
        _ = s.Summary($"Warudo's asset {type.Title}{In(type.Category)}.")
            .Param("client", "The client it is reached through.")
            .Param("id", "Its id.")
            .Line(
                $"public sealed partial class {type.Name}({Client} client, global::System.Guid id) : global::Warudo.Client.WarudoAsset(client, id)"
            )
            .Open()
            .Summary("The id of the asset type.")
            .Line($"public const string AssetTypeId = {Quote(type.Id)};");
        foreach (WarudoPort input in type.Ports("input"))
        {
            var value = PortValue.Of(input.Type);
            _ = s.Summary($"Gets the data input {input.Key}{input.Called}{Reference(input.Type)}.")
                .Line(
                    $"public global::Warudo.Client.WarudoInput<{value.Type}> {input.Name} => new(this, {Quote(input.Key)}, {value.ValueType});"
                );
        }

        _ = s.Summary("Adds an asset of this type to the opened scene.")
            .Param("client", "The client.")
            .Param("name", "Its name; Warudo names it when none is given.")
            .Param("ct", "Cancels the wait for the answer.")
            .Line("/// <returns>The new asset.</returns>")
            .Line(
                $"public static async {Task}<{type.Name}> AddAsync({Client} client, string? name = null, {Cancellation} ct = default)"
            )
            .Open()
            .Line("global::System.ArgumentNullException.ThrowIfNull(client);")
            .Line(
                "return new(client, await client.Assets.AddAsync(AssetTypeId, name, ct).ConfigureAwait(false));"
            )
            .Close()
            .Summary("Gets the assets of this type in the opened scene.")
            .Param("client", "The client.")
            .Param("ct", "Cancels the wait for the answer.")
            .Line("/// <returns>The assets.</returns>")
            .Line(
                $"public static {Task}<{List}<{type.Name}>> FindAsync({Client} client, {Cancellation} ct = default) => FindAsync(client, AssetTypeId, id => new {type.Name}(client, id), ct);"
            );
        foreach (WarudoPort trigger in type.Ports("trigger"))
        {
            _ = s.Summary($"Invokes the trigger {trigger.Key}{trigger.Called}.")
                .Param("ct", "Cancels the wait for the answer.")
                .Line("/// <returns>A task that ends when Warudo has done it.</returns>")
                .Line(
                    $"public {Task} {trigger.Name}Async({Cancellation} ct = default) => InvokeTriggerAsync({Quote(trigger.Key)}, ct);"
                );
        }

        return s.Close().ToString();
    }

    /// <summary>Which class of asset a port refers to, for its description.</summary>
    public static string Reference(string type) =>
        type.StartsWith("asset:", StringComparison.Ordinal)
            ? ", a " + type.Substring("asset:".Length).Replace("[]", " list")
            : string.Empty;

    public static string In(string category) =>
        category.Length == 0 ? string.Empty : $" in {category}";
}
