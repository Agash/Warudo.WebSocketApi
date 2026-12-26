using Warudo.Core;
using Warudo.Core.Localization;
using Warudo.Core.Scenes;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class SceneApi : ISceneApi
{
    public Task<SceneInfo> GetAsync()
    {
        Scene scene = SceneObjects.Opened();
        return Task.FromResult(
            new SceneInfo(
                scene.Name,
                [
                    .. scene
                        .GetAssetList()
                        .Select(static a => new SceneAsset(
                            a.Id,
                            a.Name,
                            a.GetTypeMeta().AssetType.id,
                            a.GetTypeMeta().AssetType.title.Localized(),
                            a.Active
                        )),
                ],
                [
                    .. TemporaryGraphs
                        .Without(scene)
                        .Select(static g => new SceneBlueprint(g.Id, g.Name, g.Enabled)),
                ]
            )
        );
    }

    public Task<SavedScene[]> ListAsync() =>
        Task.FromResult(
            Context
                .SceneManager.GetScenes()
                .Select(static s => new SavedScene(s.name, s.lastModifiedTime))
                .ToArray()
        );

    public async Task OpenAsync(string name)
    {
        if (!Context.SceneManager.HasScene(name))
        {
            throw RpcException.NotFound($"There is no saved scene '{name}'.");
        }

        await Context.SceneManager.OpenScene(name);
    }

    public async Task SaveAsync() => await SceneObjects.Opened().Save();

    public Task<SceneSelection> SelectionAsync()
    {
        Scene scene = SceneObjects.Opened();
        return Task.FromResult(
            new SceneSelection(scene.GetSelectedAsset()?.Id, scene.GetSelectedGraph()?.Id)
        );
    }

    public Task<AssetTypeInfo[]> AssetTypesAsync() =>
        Task.FromResult(
            Context
                .AssetTypeRegistry.GetRegisteredTypes()
                .Values.Select(static t => t.AssetType)
                .Select(static t => new AssetTypeInfo(
                    t.id,
                    t.title.Localized(),
                    t.category?.Localized(),
                    t.singleton
                ))
                .ToArray()
        );

    public Task<NodeTypeInfo[]> NodeTypesAsync() =>
        Task.FromResult(
            Context
                .NodeTypeRegistry.GetRegisteredTypes()
                .Values.Select(static t => t.NodeType)
                .Select(static t => new NodeTypeInfo(
                    t.id,
                    t.title.Localized(),
                    t.category?.Localized()
                ))
                .ToArray()
        );
}
