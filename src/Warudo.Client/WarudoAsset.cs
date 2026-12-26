using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace Warudo.Client;

/// <summary>
/// An asset of the opened scene. <c>Warudo.Client.Assets</c> has a class for each of Warudo's asset types; one for an asset
/// of a mod derives from this and returns a <see cref="WarudoInput{T}"/> for each data input.
/// </summary>
/// <param name="client">The client it is reached through.</param>
/// <param name="id">Its id.</param>
public class WarudoAsset(WarudoClient client, Guid id) : WarudoEntity(client, id)
{
    /// <summary>Renames it.</summary>
    /// <param name="name">Its new name.</param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when Warudo has done it.</returns>
    public Task RenameAsync(string name, CancellationToken ct = default) =>
        Client.Assets.RenameAsync(Id, name, ct);

    /// <summary>Removes it from the scene.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when Warudo has done it.</returns>
    public Task RemoveAsync(CancellationToken ct = default) => Client.Assets.RemoveAsync(Id, ct);

    /// <summary>Gets it in the form Warudo saves it, which <see cref="AssetsApi.ImportAsync"/> adds again.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The exported asset.</returns>
    public Task<JsonObject> ExportAsync(CancellationToken ct = default) =>
        Client.Assets.ExportAsync(Id, ct);

    /// <summary>Gets the assets of a type in the opened scene.</summary>
    /// <typeparam name="T">The class of the assets.</typeparam>
    /// <param name="client">The client.</param>
    /// <param name="typeId">The id of the asset type.</param>
    /// <param name="create">Makes the class from an id.</param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The assets.</returns>
    protected static async Task<ImmutableArray<T>> FindAsync<T>(
        WarudoClient client,
        string typeId,
        Func<Guid, T> create,
        CancellationToken ct
    )
        where T : WarudoAsset
    {
        ArgumentNullException.ThrowIfNull(client);
        SceneInfo scene = await client.Scene.GetAsync(ct).ConfigureAwait(false);
        return
        [
            .. scene
                .Assets.Where(a => string.Equals(a.TypeId, typeId, StringComparison.Ordinal))
                .Select(a => create(a.Id)),
        ];
    }
}
