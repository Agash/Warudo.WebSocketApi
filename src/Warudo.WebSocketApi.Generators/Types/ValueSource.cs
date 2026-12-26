namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>Writes the enums and the structured data.</summary>
internal static class ValueSource
{
    public static string Enums(IEnumerable<WarudoType> types)
    {
        SourceWriter s = new("Warudo.Client.Values");
        foreach (WarudoType type in types)
        {
            _ = s.Summary($"Warudo's {type.Id}.").Line($"public enum {type.Name} : long").Open();
            foreach (WarudoPort value in type.Ports("value"))
            {
                _ = s.Summary($"{value.Key}.").Line($"{value.Name} = {value.Type},");
            }

            _ = s.Close();
        }

        return s.ToString();
    }

    public static string Data(WarudoType type)
    {
        SourceWriter s = new("Warudo.Client.Values", "System.Text.Json");
        _ = s.Summary($"Warudo's {type.Id}. What is null keeps Warudo's default.")
            .Line($"public sealed partial record {type.Name}")
            .Open()
            .Summary("Gets how it is read and written.")
            .Line(
                $"public static WarudoValueType<{type.Name}> ValueType => field ??= new(Read, Write, new());"
            );
        List<WarudoPort> inputs = [.. type.Ports("input")];
        foreach (WarudoPort input in inputs)
        {
            _ = s.Summary($"Gets {input.Key}{input.Called}.")
                .Line($"public {PortValue.Of(input.Type).Type}? {input.Name} {{ get; init; }}");
        }

        _ = s.Line()
            .Line($"private static {type.Name} Read(JsonElement json)")
            .Open()
            .Line("StructuredData data = new(json);")
            .Line("return new()")
            .Open();
        foreach (WarudoPort input in inputs)
        {
            var value = PortValue.Of(input.Type);
            _ = s.Line(
                $"{input.Name} = data.{(value.IsValueType ? "ReadValue" : "Read")}(\"{input.Key}\", {value.ValueType}),"
            );
        }

        _ = s.Close(";")
            .Close()
            .Line()
            .Line(
                $"private static global::System.Text.Json.Nodes.JsonNode Write({type.Name} value)"
            )
            .Open()
            .Line("StructuredData data = new();");
        foreach (WarudoPort input in inputs)
        {
            var value = PortValue.Of(input.Type);
            _ = s.Line(
                $"data.{(value.IsValueType ? "WriteValue" : "Write")}(\"{input.Key}\", {value.ValueType}, value.{input.Name});"
            );
        }

        return s.Line("return data.ToJson();").Close().Close().ToString();
    }
}
