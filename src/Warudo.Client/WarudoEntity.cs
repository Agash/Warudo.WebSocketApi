namespace Warudo.Client;

/// <summary>What has data inputs and triggers: an asset, a node or a plugin.</summary>
/// <param name="client">The client it is reached through.</param>
/// <param name="id">Its id.</param>
public class WarudoEntity(WarudoClient client, Guid id)
{
    /// <summary>Gets the client it is reached through.</summary>
    public WarudoClient Client { get; } = client ?? throw new ArgumentNullException(nameof(client));

    /// <summary>Gets its id.</summary>
    public Guid Id { get; } = id;

    /// <summary>Gets its data inputs with their values, and its triggers.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>What Warudo says about it.</returns>
    public Task<EntityInfo> DescribeAsync(CancellationToken ct = default) =>
        Client.Entities.GetAsync(Id, ct);

    /// <summary>Invokes a trigger, which is a button in Warudo's editor.</summary>
    /// <param name="trigger">The trigger's key.</param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when Warudo has done it.</returns>
    public Task InvokeTriggerAsync(string trigger, CancellationToken ct = default) =>
        Client.Entities.InvokeTriggerAsync(Id, trigger, ct);
}
