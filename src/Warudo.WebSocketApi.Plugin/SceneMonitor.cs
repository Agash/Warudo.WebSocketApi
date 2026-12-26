using UnityEngine;
using Warudo.Core;
using Warudo.Core.Graphs;
using Warudo.Core.Scenes;
using Warudo.Plugins.Core.Assets.Character;

namespace Warudo.WebSocketApi;

/// <summary>
/// Notices what Warudo itself has no event for: changes of the scene's assets and blueprints, and of the expressions a
/// character shows. It looks a few times a second, and only while an application wants to know.
/// </summary>
internal sealed class SceneMonitor(WebSocketApiPlugin plugin)
{
    private const float Interval = 0.1f;

    private readonly Dictionary<Guid, int> _expressions = [];
    private float _next;
    private (Scene Scene, int Contents)? _scene;

    public void Update()
    {
        if (Time.unscaledTime < _next || Context.OpenedScene is not { } scene)
        {
            return;
        }

        _next = Time.unscaledTime + Interval;
        CompareScene(scene);
        CompareExpressions(scene);
    }

    private static int Contents(Scene scene)
    {
        HashCode contents = default;
        foreach (Asset asset in scene.GetAssetList())
        {
            contents.Add(asset.Id);
            contents.Add(asset.Name, StringComparer.Ordinal);
            contents.Add(asset.Active);
        }

        foreach (Graph graph in TemporaryGraphs.Without(scene))
        {
            contents.Add(graph.Id);
            contents.Add(graph.Name, StringComparer.Ordinal);
            contents.Add(graph.Enabled);
        }

        return contents.ToHashCode();
    }

    private void CompareScene(Scene scene)
    {
        if (!plugin.IsWanted(WarudoEvents.SceneChangedName))
        {
            _scene = null;
            return;
        }

        (Scene Scene, int Contents)? before = _scene;
        int contents = Contents(scene);
        _scene = (scene, contents);
        if (before is { } known && known.Scene == scene && known.Contents != contents)
        {
            plugin.Publish(WarudoEvents.SceneChanged(scene.Name));
        }
    }

    private void CompareExpressions(Scene scene)
    {
        if (!plugin.IsWanted(WarudoEvents.ExpressionsChangedName))
        {
            _expressions.Clear();
            return;
        }

        foreach (CharacterAsset character in scene.GetAssetList().OfType<CharacterAsset>())
        {
            // The set has no order, so neither has the number that stands for it.
            int shown = 0;
            foreach (string name in character.ActiveExpressions)
            {
                shown ^= StringComparer.Ordinal.GetHashCode(name);
            }

            bool isKnown = _expressions.TryGetValue(character.Id, out int before);
            _expressions[character.Id] = shown;
            if (isKnown && before != shown)
            {
                plugin.Publish(
                    WarudoEvents.ExpressionsChanged(character.Id, [.. character.ActiveExpressions])
                );
            }
        }
    }
}
