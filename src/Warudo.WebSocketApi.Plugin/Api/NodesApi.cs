#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using Newtonsoft.Json.Linq;
using Warudo.Core.Graphs;
using Warudo.Core.Scenes;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class NodesApi : INodesApi
{
    private const double LongestKeep = 600;

    public Task<JToken> RunAsync(
        string typeId,
        JObject? inputs,
        string? flowInput,
        double? keepSeconds
    )
    {
        SceneObjects.RequireNodeType(typeId);
        double keep = keepSeconds ?? 0;
        if (keep is not (>= 0 and <= LongestKeep))
        {
            throw RpcException.InvalidParameters("The parameter 'keepSeconds' goes from 0 to 600.");
        }

        Scene scene = SceneObjects.Opened();
        Graph graph = TemporaryGraphs.Add(scene);
        try
        {
            Node node = graph.AddNode(typeId);
            PortValues.WriteAll(node, inputs);
            graph.Enabled = true;
            string flow = flowInput ?? BlueprintsApi.DefaultFlowInput;
            if (node.FlowInputPortCollection.ContainsPort(flow))
            {
                graph.InvokeFlowAtInput(node, flow);
            }
            else if (flowInput is not null)
            {
                throw RpcException.NotFound(
                    $"The node type '{typeId}' has no flow input '{flowInput}'."
                );
            }

            JObject outputs = [];
            foreach (DataOutputPort output in node.DataOutputPortCollection.GetPorts().Values)
            {
                outputs[output.Key] = PortValues.Read(output);
            }

            return Task.FromResult<JToken>(outputs);
        }
        catch
        {
            keep = 0;
            throw;
        }
        finally
        {
            TemporaryGraphs.RemoveAsync(scene, graph, TimeSpan.FromSeconds(keep)).Forget();
        }
    }
}
