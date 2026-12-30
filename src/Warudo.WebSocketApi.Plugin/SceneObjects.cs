#pragma warning disable RCS1198 // Only refusals format ids, and .NET Standard has no string handler that would not box them.
using UnityEngine;
using Warudo.Core;
using Warudo.Core.Data;
using Warudo.Core.Graphs;
using Warudo.Core.Scenes;
using Warudo.Plugins.Core.Assets;
using Warudo.Plugins.Core.Assets.Character;

namespace Warudo.WebSocketApi;

/// <summary>Finds what a request names, or answers that it does not exist.</summary>
internal static class SceneObjects
{
    public static Scene Opened() =>
        Context.OpenedScene ?? throw RpcException.NotFound("No scene is open.");

    public static Entity Entity(Guid id) =>
        Context.EntityStore.Get(id) ?? throw RpcException.NotFound($"There is no entity {id}.");

    public static Asset Asset(Guid id) =>
        Opened().GetAsset(id) ?? throw RpcException.NotFound($"There is no asset {id}.");

    public static Graph Blueprint(Guid id) =>
        Opened().GetGraph(id) ?? throw RpcException.NotFound($"There is no blueprint {id}.");

    public static Node Node(Graph graph, Guid id) =>
        graph.GetNode(id)
        ?? throw RpcException.NotFound($"The blueprint {graph.Name} has no node {id}.");

    public static CharacterAsset Character(Guid id) =>
        Asset(id) as CharacterAsset
        ?? throw RpcException.NotFound($"The asset {id} is not a character.");

    public static DataInputPort Input(Entity entity, string key) =>
        entity.GetDataInputPort(key)
        ?? throw RpcException.NotFound($"The entity {entity.Id} has no data input '{key}'.");

    /// <summary>Checks a node type before a node is made of it.</summary>
    public static void RequireNodeType(string typeId)
    {
        if (!Context.NodeTypeRegistry.IsTypeRegistered(typeId))
        {
            throw RpcException.NotFound($"There is no node type '{typeId}'.");
        }
    }

    /// <summary>Finds an object inside an asset.</summary>
    public static Transform Object(Guid assetId, string path)
    {
        GameObject? root = (Asset(assetId) as GameObjectAsset)?.GameObject;
        if (root.IsGone())
        {
            throw RpcException.NotFound($"The asset {assetId} has no objects.");
        }

        Transform? found = path.Length == 0 ? root.transform : root.transform.Find(path);
        return found.IsGone()
            ? throw RpcException.NotFound($"The asset {assetId} has no object '{path}'.")
            : found;
    }

    /// <summary>Finds a component of an object inside an asset.</summary>
    public static T Component<T>(Guid assetId, string path, string what)
        where T : Component =>
        Object(assetId, path).TryGetComponent(out T component)
            ? component
            : throw RpcException.NotFound($"The object '{path}' has no {what}.");
}
