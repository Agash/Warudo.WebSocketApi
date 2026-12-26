using Warudo.Core.Data;
using Warudo.Core.Graphs;

namespace Warudo.WebSocketApi;

/// <summary>The data inputs one connection watches.</summary>
internal sealed class EntityWatches(WebSocketApiPlugin plugin, ApiConnection connection)
{
    private readonly Dictionary<(Guid Entity, string Key), Guid> _handles = [];

    public void Add(Entity entity, string key)
    {
        if (_handles.ContainsKey((entity.Id, key)))
        {
            return;
        }

        DataInputPort port = SceneObjects.Input(entity, key);
        _handles[(entity.Id, key)] = plugin.Watch(entity, key, () =>
            connection.Post(WarudoEvents.InputChanged(entity.Id, key, PortValues.Read(port)).Frame)
        );
    }

    /// <summary>Ends the watches of an entity: of some of its data inputs, or of all of them.</summary>
    public void Remove(Guid entityId, string[]? keys) =>
        Remove(h =>
            h.Entity == entityId && (keys is null || keys.Contains(h.Key, StringComparer.Ordinal))
        );

    public void Clear() => Remove(static _ => true);

    private void Remove(Func<(Guid Entity, string Key), bool> which)
    {
        foreach ((Guid Entity, string Key) watch in _handles.Keys.Where(which).ToArray())
        {
            plugin.Unwatch(watch.Entity, _handles[watch]);
            _ = _handles.Remove(watch);
        }
    }
}
