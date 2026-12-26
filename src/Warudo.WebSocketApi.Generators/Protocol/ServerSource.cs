using static Warudo.WebSocketApi.Generators.SourceWriter;

namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>
/// Writes the plugin's side for .NET Standard 2.1 and Newtonsoft.Json. The results write themselves, since Warudo's
/// sandbox for mods does not allow reflection.
/// </summary>
internal sealed class ServerSource(ProtocolTable table)
{
    private const string Namespace = "Warudo.WebSocketApi";
    private const string Json = "Newtonsoft.Json.Linq";

    public IEnumerable<(string Name, string Source)> Files()
    {
        yield return ("RpcErrorCode", Errors());
        yield return ("Results", Results());
        yield return ("IWarudoApi", Interfaces());
        yield return ("WarudoApiDispatcher", Dispatcher());
        yield return ("WarudoEvents", Events());
    }

    private static string TypeName(ProtocolType type) =>
        type.Element switch
        {
            "guid" => "global::System.Guid",
            "time" => "long",
            "color" or "vector" => "double[]",
            "json" => "JToken",
            "object" => "JObject",
            string element => element,
        }
        + (type.IsList ? "[]" : string.Empty)
        + (type.IsOptional ? "?" : string.Empty);

    private static string Parameters(ProtocolDeclaration method) =>
        string.Join(
            ", ",
            method.Fields.Select(field => $"{TypeName(field.ValueType)} {field.Name}")
        );

    private bool IsValueType(ProtocolType type) =>
        !type.IsList
        && (
            type.Element is "int" or "double" or "bool" or "guid" or "time"
            || table.IsEnum(type.Element)
        );

    // The JSON of a value. Lists and optional values handle their elements and null.
    private string Token(ProtocolType type, string value)
    {
        if (type.IsList || type.Element is "color" or "vector")
        {
            string item = type.Element switch
            {
                "guid" => "new JValue(item.ToString())",
                string element when table.IsRecord(element) => "item.ToJson()",
                _ => "new JValue(item)",
            };
            string list =
                $"new JArray(global::System.Linq.Enumerable.Select({value}, static item => {item}))";
            return type.IsOptional ? $"{value} is null ? null : {list}" : list;
        }

        return type.Element switch
        {
            "json" or "object" => value,
            "guid" => type.IsOptional ? $"{value}?.ToString()" : $"{value}.ToString()",
            string element when table.IsRecord(element) => $"{value}.ToJson()",
            _ => value,
        };
    }

    private string Errors()
    {
        SourceWriter s = new(Namespace);
        _ = s.Summary("Why a call failed: the codes of JSON-RPC 2.0 and the plugin's own.")
            .Line("public enum RpcErrorCode")
            .Open();
        foreach (ProtocolDeclaration error in table.Of("error"))
        {
            _ = s.Summary(error.Summary).Line($"{Pascal(error.Name)} = {error.Second},");
        }

        return s.Close().ToString();
    }

    private string Results()
    {
        SourceWriter s = new(Namespace, Json);
        foreach (ProtocolDeclaration type in table.Of("enum"))
        {
            _ = s.Summary(type.Summary).Line($"public enum {type.Name}").Open();
            foreach (ProtocolField value in type.Fields)
            {
                _ = s.Summary(value.Summary).Line($"{value.Pascal},");
            }

            _ = s.Close();
        }

        foreach (ProtocolDeclaration type in table.Of("record"))
        {
            _ = s.Summary(type.Summary);
            foreach (ProtocolField field in type.Fields)
            {
                _ = s.Param(field.Name, field.Summary);
            }

            _ = s.Line($"public sealed class {type.Name}({Parameters(type)})").Open();
            foreach (ProtocolField field in type.Fields)
            {
                _ = s.Summary(field.Summary)
                    .Line(
                        $"public {TypeName(field.ValueType)} {field.Pascal} {{ get; }} = {field.Name};"
                    );
            }

            _ = s.Summary("Writes it as JSON.")
                .Line("/// <returns>The JSON.</returns>")
                .Line("public JObject ToJson() => new()");
            Members(s, type.Fields, static field => field.Pascal);
            _ = s.Close();
        }

        return s.ToString();
    }

    private void Members(
        SourceWriter s,
        List<ProtocolField> fields,
        Func<ProtocolField, string> value
    )
    {
        _ = s.Open();
        foreach (ProtocolField field in fields)
        {
            _ = s.Line($"[\"{field.Name}\"] = {Token(field.ValueType, value(field))},");
        }

        _ = s.Close(";");
    }

    private string Interfaces()
    {
        SourceWriter s = new(Namespace, Json, "System.Threading.Tasks");
        _ = s.Summary("What the plugin does for one connection.")
            .Line("public interface IWarudoApi")
            .Open();
        foreach (ProtocolDeclaration group in table.Of("group"))
        {
            _ = s.Summary($"Gets the methods for {Camel(group.Summary)}")
                .Line($"I{group.Second}Api {group.Second} {{ get; }}");
        }

        _ = s.Close();
        foreach (ProtocolDeclaration group in table.Of("group"))
        {
            _ = s.Summary(group.Summary).Line($"public interface I{group.Second}Api").Open();
            foreach (
                ProtocolDeclaration method in table.Of("method").Where(m => m.Group == group.Name)
            )
            {
                _ = s.Summary(method.Summary);
                foreach (ProtocolField parameter in method.Fields)
                {
                    _ = s.Param(parameter.Name, parameter.Summary);
                }

                string result = method.Result is null
                    ? string.Empty
                    : $"<{TypeName(method.Result)}>";
                _ = s.Line("/// <returns>What the client is answered with.</returns>")
                    .Line($"Task{result} {method.Action}Async({Parameters(method)});");
            }

            _ = s.Close();
        }

        return s.ToString();
    }

    private string Argument(ProtocolField parameter)
    {
        ProtocolType type = parameter.ValueType;
        if (table.IsEnum(type.Element))
        {
            string text =
                $"RpcParameters.{(type.IsOptional ? "Optional" : "Required")}<string>(parameters, \"{parameter.Name}\")";
            return $"Read{type.Element}({text}, \"{parameter.Name}\")";
        }

        string read = (type.IsOptional, IsValueType(type)) switch
        {
            (false, _) => "Required",
            (_, true) => "OptionalValue",
            _ => "Optional",
        };
        return $"RpcParameters.{read}<{TypeName(type with { IsOptional = false })}>(parameters, \"{parameter.Name}\")";
    }

    private string Dispatcher()
    {
        var groups = table
            .Of("group")
            .ToDictionary(static g => g.Name, static g => g.Second, StringComparer.Ordinal);
        SourceWriter s = new(Namespace, Json, "System.Threading.Tasks");
        _ = s.Summary("Calls the method of an IWarudoApi that a request names.")
            .Line("public static class WarudoApiDispatcher")
            .Open()
            .Summary("The version of the protocol.")
            .Line($"public const int ProtocolVersion = {table.Version};")
            .Summary("Calls a method.")
            .Param("api", "What implements it.")
            .Param("method", "Its name.")
            .Param("parameters", "Its named parameters, or null.")
            .Line("/// <returns>The result as JSON, or null when it has none.</returns>")
            .Line(
                "/// <exception cref=\"RpcException\">There is no such method, or a parameter is missing or wrong.</exception>"
            )
            .Line(
                "public static async Task<JToken?> DispatchAsync(IWarudoApi api, string method, JObject? parameters)"
            )
            .Open()
            .Line("switch (method)")
            .Open();
        foreach (ProtocolDeclaration method in table.Of("method"))
        {
            string arguments = string.Join(", ", method.Fields.Select(Argument));
            string call =
                $"await api.{groups[method.Group]}.{method.Action}Async({arguments}).ConfigureAwait(true);";
            _ = s.Line($"case \"{method.Name}\":").Open();
            _ = method.Result is null
                ? s.Line(call).Line("return null;")
                : s.Line($"{TypeName(method.Result)} result = {call}")
                    .Line($"return {Token(method.Result, "result")};");
            _ = s.Close();
        }

        _ = s.Line("default:")
            .Line(
                "    throw new RpcException(RpcErrorCode.MethodNotFound, $\"There is no method '{method}'.\");"
            )
            .Close()
            .Close();
        foreach (ProtocolDeclaration type in table.Of("enum"))
        {
            _ = s.Line()
                .Line($"private static {type.Name}? Read{type.Name}(string? text, string name) =>")
                .Line("    text switch")
                .Line("    {")
                .Line("        null => null,");
            foreach (ProtocolField value in type.Fields)
            {
                _ = s.Line($"        \"{value.Name}\" => {type.Name}.{value.Pascal},");
            }

            string values = string.Join(", ", type.Fields.Select(static v => v.Name));
            _ = s.Line(
                    $"        _ => throw new RpcException(RpcErrorCode.InvalidParameters, $\"'{{name}}' is one of {values}.\"),"
                )
                .Line("    };");
        }

        return s.Close().ToString();
    }

    private string Events()
    {
        SourceWriter s = new(Namespace, Json);
        _ = s.Summary("The events the plugin sends.")
            .Line("public static class WarudoEvents")
            .Open();
        foreach (ProtocolDeclaration notice in table.Of("event", "notice"))
        {
            _ = s.Summary($"The name of {notice.Name}: {notice.Summary}")
                .Line($"public const string {notice.Second}Name = \"{notice.Name}\";")
                .Summary(notice.Summary);
            foreach (ProtocolField field in notice.Fields)
            {
                _ = s.Param(field.Name, field.Summary);
            }

            _ = s.Line("/// <returns>The event.</returns>")
                .Line(
                    $"public static RpcNotification {notice.Second}({Parameters(notice)}) => new({notice.Second}Name, new JObject"
                );
            _ = s.Open();
            foreach (ProtocolField field in notice.Fields)
            {
                _ = s.Line($"[\"{field.Name}\"] = {Token(field.ValueType, field.Name)},");
            }

            _ = s.Close(");");
        }

        string names = string.Join(", ", table.Of("event").Select(static e => $"{e.Second}Name"));
        return s.Summary("The events a connection can subscribe to.")
            .Line($"public static readonly string[] Subscribable = {{ {names} }};")
            .Close()
            .ToString();
    }
}
