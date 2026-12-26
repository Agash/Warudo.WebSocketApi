using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Warudo.Client.Values;

namespace Warudo.Client;

/// <summary>A data input of an asset, a node or a plugin.</summary>
/// <typeparam name="T">The type of its value.</typeparam>
/// <param name="entity">Whose it is.</param>
/// <param name="key">Its key.</param>
/// <param name="type">How its value is read and written.</param>
public sealed class WarudoInput<T>(WarudoEntity entity, string key, WarudoValueType<T> type)
{
    /// <summary>Gets its key.</summary>
    public string Key => key;

    /// <summary>Gets the value.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>The value.</returns>
    public async Task<T> GetAsync(CancellationToken ct = default)
    {
        JsonElement value = await entity
            .Client.Entities.GetInputAsync(entity.Id, key, ct)
            .ConfigureAwait(false);
        try
        {
            return type.Read(value);
        }
        catch (Exception ex)
            when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new WarudoException($"The data input '{key}' has a value of another type.", ex);
        }
    }

    /// <summary>Sets the value, as editing it in Warudo does.</summary>
    /// <param name="value">The value.</param>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when Warudo has set it.</returns>
    public Task SetAsync(T value, CancellationToken ct = default) =>
        entity.Client.Entities.SetInputAsync(entity.Id, key, type.Write(value), ct);

    /// <summary>Sets it back to its default.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when Warudo has set it.</returns>
    public Task ResetAsync(CancellationToken ct = default) =>
        entity.Client.Entities.ResetInputAsync(entity.Id, key, ct);

    /// <summary>
    /// Has <see cref="WarudoClient.InputChanged"/> raised when the value changes, until the scene is closed or the
    /// connection ends.
    /// </summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when it is watched.</returns>
    public Task WatchAsync(CancellationToken ct = default) =>
        entity.Client.Entities.WatchAsync(entity.Id, [key], ct);

    /// <summary>Ends the watch.</summary>
    /// <param name="ct">Cancels the wait for the answer.</param>
    /// <returns>A task that ends when it is no longer watched.</returns>
    public Task UnwatchAsync(CancellationToken ct = default) =>
        entity.Client.Entities.UnwatchAsync(entity.Id, [key], ct);

    /// <summary>Reads the new value from <see cref="WarudoClient.InputChanged"/>, when it is this data input that changed.</summary>
    /// <param name="change">What the event says.</param>
    /// <param name="value">The new value.</param>
    /// <returns>Whether it is this data input.</returns>
    public bool TryRead(InputChangedEventArgs change, [MaybeNullWhen(false)] out T value)
    {
        ArgumentNullException.ThrowIfNull(change);
        bool isThis =
            change.EntityId == entity.Id
            && string.Equals(change.Key, key, StringComparison.Ordinal);
        value = isThis ? type.Read(change.Value) : default;
        return isThis;
    }
}
