using Cysharp.Threading.Tasks;
using Warudo.Core.Graphs;
using Warudo.Core.Scenes;

namespace Warudo.WebSocketApi;

/// <summary>
/// The blueprints that <c>node.run</c> puts a node into, since a node works only inside one. They are no part of the
/// scene as applications see it.
/// </summary>
internal static class TemporaryGraphs
{
    private const string Name = "WebSocket API (temporary)";

    /// <summary>The blueprints of a scene without the temporary ones.</summary>
    public static IEnumerable<Graph> Without(Scene scene) =>
        scene.GetGraphList().Where(static g => g.Name != Name);

    public static Graph Add(Scene scene)
    {
        Graph graph = new() { Name = Name };
        scene.AddGraph(graph);
        return graph;
    }

    public static async UniTaskVoid RemoveAsync(Scene scene, Graph graph, TimeSpan after)
    {
        if (after > TimeSpan.Zero)
        {
            await UniTask.Delay(after, DelayType.UnscaledDeltaTime);
        }

        if (scene.GetGraph(graph.Id) is not null)
        {
            scene.RemoveGraph(graph.Id);
        }
    }

    /// <summary>Removes those that were there when the scene was saved.</summary>
    public static void RemoveSaved(Scene scene)
    {
        foreach (Graph graph in scene.GetGraphList().Where(static g => g.Name == Name).ToArray())
        {
            scene.RemoveGraph(graph.Id);
        }
    }
}
