#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json.Linq;
using Warudo.Core;
using Warudo.Core.Scenes;
using Warudo.Core.Serializations;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class AssetsApi : IAssetsApi
{
    public Task<Guid> AddAsync(string typeId, string? name)
    {
        if (!Context.AssetTypeRegistry.IsTypeRegistered(typeId))
        {
            throw RpcException.NotFound($"There is no asset type '{typeId}'.");
        }

        Asset asset = SceneObjects.Opened().AddAsset(typeId);
        if (!string.IsNullOrEmpty(name))
        {
            asset.Name = name;
        }

        Context.Service.BroadcastOpenedScene();
        return Task.FromResult(asset.Id);
    }

    public Task RemoveAsync(Guid assetId)
    {
        SceneObjects.Opened().RemoveAsset(SceneObjects.Asset(assetId).Id);
        Context.Service.BroadcastOpenedScene();
        return Task.CompletedTask;
    }

    public Task RenameAsync(Guid assetId, string name)
    {
        SceneObjects.Asset(assetId).Name = name;
        Context.Service.BroadcastOpenedScene();
        return Task.CompletedTask;
    }

    public Task<JObject> ExportAsync(Guid assetId) =>
        Task.FromResult(JObject.FromObject(SceneObjects.Asset(assetId).Serialize()));

    public Task<Guid> ImportAsync(JObject asset)
    {
        SerializedAsset serialized = ExportedIds.Renew(asset).ToObject<SerializedAsset>()
            ?? throw RpcException.InvalidParameters("This is not an exported asset.");
        Asset added = SceneObjects.Opened().DeserializeAsset(serialized);
        Context.Service.BroadcastOpenedScene();
        return Task.FromResult(added.Id);
    }
}
