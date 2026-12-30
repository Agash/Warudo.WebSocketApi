#pragma warning disable RCS1198 // Only refusals format ids, and .NET Standard has no string handler that would not box them.
#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json.Linq;
using UnityEngine;
using Warudo.Core;
using Warudo.Core.Graphs;
using Warudo.Core.Serializations;
using Warudo.WebSocketApi.Nodes;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class BlueprintsApi : IBlueprintsApi
{
    public const string DefaultFlowInput = "Enter";

    public Task<JObject> ExportAsync(Guid blueprintId) =>
        Task.FromResult(JObject.FromObject(SceneObjects.Blueprint(blueprintId).Serialize()));

    public Task<Guid> ImportAsync(JObject blueprint)
    {
        SerializedGraph serialized = ExportedIds.Renew(blueprint).ToObject<SerializedGraph>()
            ?? throw RpcException.InvalidParameters("This is not an exported blueprint.");
        return ChangedAsync(SceneObjects.Opened().DeserializeGraph(serialized).Id);
    }

    public Task<Guid> CreateAsync(string name)
    {
        Graph graph = new() { Name = name, Enabled = true };
        SceneObjects.Opened().AddGraph(graph);
        return ChangedAsync(graph.Id);
    }

    public Task RemoveAsync(Guid blueprintId)
    {
        SceneObjects.Opened().RemoveGraph(SceneObjects.Blueprint(blueprintId).Id);
        return ChangedAsync(blueprintId);
    }

    public Task RenameAsync(Guid blueprintId, string name)
    {
        SceneObjects.Blueprint(blueprintId).Name = name;
        return ChangedAsync(blueprintId);
    }

    public Task SetEnabledAsync(Guid blueprintId, bool enabled)
    {
        SceneObjects.Blueprint(blueprintId).Enabled = enabled;
        return ChangedAsync(blueprintId);
    }

    public Task<Guid> AddNodeAsync(
        Guid blueprintId,
        string typeId,
        JObject? inputs,
        double? x,
        double? y
    )
    {
        SceneObjects.RequireNodeType(typeId);
        Graph graph = SceneObjects.Blueprint(blueprintId);
        Node node = graph.AddNode(typeId);
        try
        {
            PortValues.WriteAll(node, inputs);
        }
        catch
        {
            graph.RemoveNode(node.Id);
            throw;
        }

        node.GraphPosition = new Vector2((float)(x ?? 0), (float)(y ?? 0));
        return ChangedAsync(node.Id);
    }

    public Task RemoveNodeAsync(Guid blueprintId, Guid nodeId)
    {
        Graph graph = SceneObjects.Blueprint(blueprintId);
        graph.RemoveNode(SceneObjects.Node(graph, nodeId).Id);
        return ChangedAsync(blueprintId);
    }

    public Task<bool> ConnectFlowAsync(
        Guid blueprintId,
        Guid fromNode,
        string fromPort,
        Guid toNode,
        string toPort
    )
    {
        (Graph graph, Node from, Node to) = Ends(blueprintId, fromNode, toNode);
        return ChangedAsync(graph.AddFlowConnection(from, fromPort, to, toPort));
    }

    public Task DisconnectFlowAsync(
        Guid blueprintId,
        Guid fromNode,
        string fromPort,
        Guid toNode,
        string toPort
    )
    {
        (Graph graph, Node from, Node to) = Ends(blueprintId, fromNode, toNode);
        graph.RemoveFlowConnection(from, fromPort, to, toPort);
        return ChangedAsync(blueprintId);
    }

    public Task<bool> ConnectDataAsync(
        Guid blueprintId,
        Guid fromNode,
        string fromPort,
        Guid toNode,
        string toPort
    )
    {
        (Graph graph, Node from, Node to) = Ends(blueprintId, fromNode, toNode);
        return ChangedAsync(graph.AddDataConnection(from, fromPort, to, toPort));
    }

    public Task DisconnectDataAsync(
        Guid blueprintId,
        Guid fromNode,
        string fromPort,
        Guid toNode,
        string toPort
    )
    {
        (Graph graph, Node from, Node to) = Ends(blueprintId, fromNode, toNode);
        graph.RemoveDataConnection(from, fromPort, to, toPort);
        return ChangedAsync(blueprintId);
    }

    public Task InvokeFlowAsync(Guid blueprintId, Guid nodeId, string? flowInput)
    {
        Graph graph = SceneObjects.Blueprint(blueprintId);
        Node node = SceneObjects.Node(graph, nodeId);
        string flow = flowInput ?? DefaultFlowInput;
        if (!node.FlowInputPortCollection.ContainsPort(flow))
        {
            throw RpcException.NotFound($"The node {nodeId} has no flow input '{flow}'.");
        }

        graph.InvokeFlowAtInput(node, flow);
        return Task.CompletedTask;
    }

    public Task<string[]> EventNamesAsync() =>
        Task.FromResult(
            Listeners()
                .Select(static n => n.EventName)
                .Where(static name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.Ordinal)
                .ToArray()
        );

    public Task<int> FireEventAsync(string name, string[]? texts, double[]? numbers)
    {
        OnWebSocketApiEventNode[] listeners = [.. Listeners().Where(n => n.EventName == name)];
        foreach (OnWebSocketApiEventNode listener in listeners)
        {
            listener.Fire(texts ?? [], numbers ?? []);
        }

        return Task.FromResult(listeners.Length);
    }

    private static IEnumerable<OnWebSocketApiEventNode> Listeners() =>
        SceneObjects
            .Opened()
            .GetGraphList()
            .Where(static g => g.Enabled)
            .SelectMany(static g => g.GetNodes().Values)
            .OfType<OnWebSocketApiEventNode>();

    private static (Graph Graph, Node From, Node To) Ends(Guid blueprintId, Guid from, Guid to)
    {
        Graph graph = SceneObjects.Blueprint(blueprintId);
        return (graph, SceneObjects.Node(graph, from), SceneObjects.Node(graph, to));
    }

    // Has Warudo's editor show the change.
    private static Task<T> ChangedAsync<T>(T result)
    {
        Context.Service.BroadcastOpenedScene();
        return Task.FromResult(result);
    }
}
