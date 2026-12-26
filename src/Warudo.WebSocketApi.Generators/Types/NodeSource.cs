using static Warudo.WebSocketApi.Generators.SourceWriter;

namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>Writes the class of a node type.</summary>
internal static class NodeSource
{
    public static string Class(WarudoType type)
    {
        SourceWriter s = new("Warudo.Client.Nodes", "System.Text.Json");
        _ = s.Summary(
                $"Warudo's node {type.Title}{AssetSource.In(type.Category)}. A data input that is null keeps its default."
            )
            .Line(
                $"public sealed partial class {type.Name} : global::Warudo.Client.WarudoNode<{type.Name}.Outputs>"
            )
            .Open()
            .Summary("The id of the node type.")
            .Line($"public const string NodeTypeId = {Quote(type.Id)};")
            .Line()
            .Line("/// <inheritdoc/>")
            .Line("public override string TypeId => NodeTypeId;");
        List<WarudoPort> inputs = [.. type.Ports("input")];
        foreach (WarudoPort input in inputs)
        {
            _ = s.Summary(
                    $"Gets or sets the data input {input.Key}{input.Called}{AssetSource.Reference(input.Type)}."
                )
                .Line($"public {PortValue.Of(input.Type).Type}? {input.Name} {{ get; set; }}");
        }

        List<WarudoPort> flows = [.. type.Ports("flowInput")];
        if (flows.Count > 0)
        {
            string first = flows.Exists(static f => f.Key == "Enter") ? "Enter" : flows[0].Key;
            _ = s.Line()
                .Line("/// <inheritdoc/>")
                .Line($"protected override string DefaultFlowInput => {Quote(first)};");
        }

        _ = s.Line()
            .Line("/// <inheritdoc/>")
            .Line(
                "protected override void WriteInputs(global::System.Text.Json.Nodes.JsonObject inputs)"
            )
            .Open()
            .Line("global::System.ArgumentNullException.ThrowIfNull(inputs);");
        foreach (WarudoPort input in inputs)
        {
            var value = PortValue.Of(input.Type);
            _ = s.Line(
                $"if ({input.Name} is not null) {{ inputs[{Quote(input.Key)}] = {value.ValueType}.Write({input.Name}{(value.IsValueType ? ".Value" : string.Empty)}); }}"
            );
        }

        _ = s.Close()
            .Line()
            .Line("/// <inheritdoc/>")
            .Line("protected override Outputs ReadOutputs(JsonElement json) => new(json);");
        if (flows.Count > 0)
        {
            _ = s.Summary("The keys of the flow inputs.")
                .Line("public static class FlowInputs")
                .Open();
            foreach (WarudoPort flow in flows)
            {
                _ = s.Summary($"{flow.Key}{flow.Called}.")
                    .Line($"public const string {flow.Name} = {Quote(flow.Key)};");
            }

            _ = s.Close();
        }

        Outputs(s, [.. type.Ports("output")]);
        return s.Close().ToString();
    }

    private static void Outputs(SourceWriter s, List<WarudoPort> outputs)
    {
        _ = s.Summary("What a run put out.")
            .Line("public sealed class Outputs")
            .Open()
            .Line("internal Outputs(JsonElement json)")
            .Open()
            .Line("Raw = json;");
        foreach (WarudoPort output in outputs)
        {
            _ = s.Line(
                $"{output.Name} = ReadOutput(json, {Quote(output.Key)}, {PortValue.Of(output.Type).ValueType});"
            );
        }

        _ = s.Close()
            .Summary("Gets all data outputs by key, in Warudo's serialized form.")
            .Line("public JsonElement Raw { get; }");
        foreach (WarudoPort output in outputs)
        {
            _ = s.Summary(
                    $"Gets the data output {output.Key}{output.Called}{AssetSource.Reference(output.Type)}."
                )
                .Line($"public {PortValue.Of(output.Type).Type} {output.Name} {{ get; }}");
        }

        _ = s.Close();
    }
}
