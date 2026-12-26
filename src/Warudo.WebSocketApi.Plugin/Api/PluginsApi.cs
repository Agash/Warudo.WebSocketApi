using Warudo.Core;
using Warudo.Core.Localization;
using Warudo.Core.Plugins;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class PluginsApi : IPluginsApi
{
    public Task<PluginInfo[]> ListAsync() =>
        Task.FromResult(Context.PluginManager.GetPlugins().Select(Describe).ToArray());

    public Task MessageAsync(string pluginId, string action, string? payload)
    {
        Plugin plugin = Context.PluginManager.GetPlugin(pluginId)
            ?? throw RpcException.NotFound($"There is no plugin '{pluginId}'.");
        plugin.OnMessageReceived(action, payload ?? string.Empty);
        return Task.CompletedTask;
    }

    private static PluginInfo Describe(Plugin plugin)
    {
        PluginType type = plugin.GetTypeMeta().PluginType;
        return new PluginInfo(type.id, plugin.Id, type.name.Localized(), type.version, type.author);
    }
}
