using System.Text.Json;
using System.Text.Json.Nodes;
using Warudo.Client.Values;

namespace Warudo.Client;

/// <summary>
/// A node to run once or to add to a blueprint. <c>Warudo.Client.Nodes</c> has a class for each of Warudo's node types; one
/// for a node of a mod derives from this.
/// </summary>
/// <typeparam name="TOutputs">What a run puts out.</typeparam>
public abstract class WarudoNode<TOutputs>
{
    /// <summary>Gets the id of the node type.</summary>
    public abstract string TypeId { get; }

    /// <summary>Gets the flow input that <see cref="RunAsync"/> runs, or null for a node that only computes.</summary>
    protected virtual string? DefaultFlowInput => null;

    /// <summary>Runs a node of this type once, without a blueprint.</summary>
    /// <param name="client">The client.</param>
    /// <param name="flowInput">The key of the flow input to run; the node's first when none is given.</param>
    /// <param name="keep">
    /// How long the node stays, up to ten minutes. Give a node with a transition the time that takes, since the transition
    /// ends with the node.
    /// </param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>Its data outputs.</returns>
    public async Task<TOutputs> RunAsync(
        WarudoClient client,
        string? flowInput = null,
        TimeSpan? keep = null,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(client);
        JsonElement outputs = await client
            .Nodes.RunAsync(TypeId, Inputs(), flowInput ?? DefaultFlowInput, keep?.TotalSeconds, ct)
            .ConfigureAwait(false);
        try
        {
            return ReadOutputs(outputs);
        }
        catch (Exception ex)
            when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new WarudoException(
                $"A data output of the node '{TypeId}' has another type.",
                ex
            );
        }
    }

    /// <summary>Adds a node of this type to a blueprint.</summary>
    /// <param name="client">The client.</param>
    /// <param name="blueprintId">The blueprint.</param>
    /// <param name="x">Where it stands, from the left.</param>
    /// <param name="y">Where it stands, from the top.</param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The id of the new node.</returns>
    public Task<Guid> AddToBlueprintAsync(
        WarudoClient client,
        Guid blueprintId,
        double? x = null,
        double? y = null,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.Blueprints.AddNodeAsync(blueprintId, TypeId, Inputs(), x, y, ct);
    }

    /// <summary>Reads a data output.</summary>
    /// <typeparam name="T">Its type.</typeparam>
    /// <param name="outputs">All data outputs by key.</param>
    /// <param name="key">Its key.</param>
    /// <param name="type">How it is read.</param>
    /// <returns>Its value.</returns>
    protected static T ReadOutput<T>(JsonElement outputs, string key, WarudoValueType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Read(outputs.TryGetProperty(key, out JsonElement value) ? value : default);
    }

    /// <summary>Writes the data inputs that are set.</summary>
    /// <param name="inputs">Takes them by key.</param>
    protected abstract void WriteInputs(JsonObject inputs);

    /// <summary>Reads what a run put out.</summary>
    /// <param name="json">The data outputs by key.</param>
    /// <returns>The outputs.</returns>
    protected abstract TOutputs ReadOutputs(JsonElement json);

    private JsonObject Inputs()
    {
        JsonObject inputs = [];
        WriteInputs(inputs);
        return inputs;
    }
}
