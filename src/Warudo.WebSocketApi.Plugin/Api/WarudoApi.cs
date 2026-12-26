namespace Warudo.WebSocketApi.Api;

/// <summary>What Warudo does for one connection. Everything runs on Warudo's main thread.</summary>
internal sealed class WarudoApi(EntityWatches watches) : IWarudoApi
{
    public ISceneApi Scene { get; } = new SceneApi();

    public IPluginsApi Plugins { get; } = new PluginsApi();

    public IAssetsApi Assets { get; } = new AssetsApi();

    public IEntitiesApi Entities { get; } = new EntitiesApi(watches);

    public INodesApi Nodes { get; } = new NodesApi();

    public IBlueprintsApi Blueprints { get; } = new BlueprintsApi();

    public ICharactersApi Characters { get; } = new CharactersApi();

    public IGameObjectsApi GameObjects { get; } = new GameObjectsApi();

    public IUiApi Ui { get; } = new UiApi();
}
