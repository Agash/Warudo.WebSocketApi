#pragma warning disable RCS1198 // Only refusals format ids, and .NET Standard has no string handler that would not box them.
#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json.Linq;
using Warudo.Core.Data;
using Warudo.Core.Graphs;
using Warudo.Core.Localization;
using Warudo.Core.Plugins;
using Warudo.Core.Scenes;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class EntitiesApi(EntityWatches watches) : IEntitiesApi
{
    public Task<EntityInfo> GetAsync(Guid entityId)
    {
        Entity entity = SceneObjects.Entity(entityId);
        (string? typeId, string? title, string? name) = entity switch
        {
            Asset a => (a.GetTypeMeta().AssetType.id, a.GetTypeMeta().AssetType.title, a.Name),
            Node n => (n.GetTypeMeta().NodeType.id, n.GetTypeMeta().NodeType.title, n.Name),
            Plugin p => (p.PluginId, p.GetTypeMeta().PluginType.name, null),
            _ => default,
        };
        return Task.FromResult(
            new EntityInfo(
                entity.Id,
                typeId,
                title?.Localized(),
                name,
                [
                    .. entity
                        .DataInputPortCollection.GetPorts()
                        .Values.Select(static p => new EntityInput(
                            p.Key,
                            (p.Properties.label ?? p.Key).Localized(),
                            p.Type.ToString(),
                            PortValues.Read(p)
                        )),
                ],
                [.. entity.TriggerPortCollection.GetPorts().Keys]
            )
        );
    }

    public Task<JToken> GetInputAsync(Guid entityId, string key) =>
        Task.FromResult(PortValues.Read(SceneObjects.Input(SceneObjects.Entity(entityId), key)));

    public Task SetInputAsync(Guid entityId, string key, JToken value)
    {
        Entity entity = SceneObjects.Entity(entityId);
        PortValues.Write(entity, SceneObjects.Input(entity, key), value);
        entity.BroadcastDataInput(key);
        return Task.CompletedTask;
    }

    public Task ResetInputAsync(Guid entityId, string key)
    {
        Entity entity = SceneObjects.Entity(entityId);
        entity.ResetDataInput(SceneObjects.Input(entity, key).Key, broadcast: true);
        return Task.CompletedTask;
    }

    public Task InvokeTriggerAsync(Guid entityId, string trigger)
    {
        Entity entity = SceneObjects.Entity(entityId);
        if (entity.GetTriggerPort(trigger) is null)
        {
            throw RpcException.NotFound($"The entity {entityId} has no trigger '{trigger}'.");
        }

        entity.InvokeTrigger(trigger);
        return Task.CompletedTask;
    }

    public Task WatchAsync(Guid entityId, string[]? keys)
    {
        Entity entity = SceneObjects.Entity(entityId);
        foreach (string key in keys ?? [.. entity.DataInputPortCollection.GetPorts().Keys])
        {
            watches.Add(entity, key);
        }

        return Task.CompletedTask;
    }

    public Task UnwatchAsync(Guid entityId, string[]? keys)
    {
        watches.Remove(entityId, keys);
        return Task.CompletedTask;
    }
}
