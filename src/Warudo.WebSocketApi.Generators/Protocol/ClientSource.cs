namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>Writes the client's side for .NET and System.Text.Json, without reflection.</summary>
internal sealed class ClientSource(ProtocolTable table)
{
    private const string Namespace = "Warudo.Client";
    private const string Cancellation = "global::System.Threading.CancellationToken";

    private static readonly string[] _usings =
    [
        "System",
        "System.Collections.Immutable",
        "System.Text.Json",
        "System.Text.Json.Nodes",
        "System.Threading.Tasks",
        "Warudo.Client.Internal",
        "Warudo.Client.Values",
    ];

    public IEnumerable<(string Name, string Source)> Files()
    {
        yield return ("WarudoErrorCode", Errors());
        yield return ("Results", Results());
        yield return ("Events", Events());
        yield return ("WarudoEventNames", EventNames());
        yield return ("WarudoClient", Client());
        foreach (ProtocolDeclaration group in table.Of("group"))
        {
            yield return ($"{group.Second}Api", Group(group));
        }
    }

    // The name of the method in Wire that reads or writes an element.
    private static string Codec(ProtocolType type) =>
        type.Element switch
        {
            "string" => "Text",
            "int" => "Integer",
            "double" => "Number",
            "bool" => "Boolean",
            "guid" => "Id",
            "time" => "Time",
            "color" => "Color",
            "vector" => "Vector",
            "json" => "Json",
            "object" => "Object",
            _ => string.Empty,
        };

    private static string TypeName(ProtocolType type, bool isParameter)
    {
        string element = type.Element switch
        {
            "guid" => "Guid",
            "time" => "DateTimeOffset",
            "color" => "WarudoColor",
            "vector" => "global::System.Numerics.Vector4",
            "json" => isParameter ? "JsonNode?" : "JsonElement",
            "object" => "JsonObject",
            string name => name,
        };
        return (type.IsList, isParameter) switch
            {
                (true, true) => $"global::System.Collections.Generic.IEnumerable<{element}>",
                (true, false) => $"ImmutableArray<{element}>",
                _ => element,
            } + (type.IsOptional ? "?" : string.Empty);
    }

    // An enum's values are texts on the wire.
    private static void EnumNames(SourceWriter s, ProtocolDeclaration type)
    {
        _ = s.Line()
            .Line($"internal static class {type.Name}Names")
            .Open()
            .Line($"public static {type.Name} Read(JsonElement json) => Wire.ReadText(json) switch")
            .Open();
        foreach (ProtocolField value in type.Fields)
        {
            _ = s.Line($"\"{value.Name}\" => {type.Name}.{value.Pascal},");
        }

        _ = s.Line($"string other => throw new JsonException($\"'{{other}}' is no {type.Name}.\"),")
            .Close(";")
            .Line()
            .Line(
                $"public static JsonNode Write({type.Name} value) => JsonValue.Create(value switch"
            )
            .Open();
        foreach (ProtocolField value in type.Fields)
        {
            _ = s.Line($"{type.Name}.{value.Pascal} => \"{value.Name}\",");
        }

        _ = s.Line("_ => throw new ArgumentOutOfRangeException(nameof(value)),")
            .Close(");")
            .Close();
    }

    private string Reader(ProtocolType type)
    {
        string owner = table.IsEnum(type.Element) ? type.Element + "Names" : type.Element;
        return Codec(type) is { Length: > 0 } codec ? $"Wire.Read{codec}" : $"{owner}.Read";
    }

    private bool IsValueType(ProtocolType type) =>
        type.IsList
        || type.Element
            is "int"
                or "double"
                or "bool"
                or "guid"
                or "time"
                or "color"
                or "vector"
                or "json"
        || table.IsEnum(type.Element);

    private string ReadField(ProtocolField field, string from)
    {
        ProtocolType type = field.ValueType;
        string method = (type.IsOptional, type.IsList) switch
        {
            (false, false) => "Required",
            (false, true) => "RequiredList",
            _ => IsValueType(type) ? "OptionalValue" : "Optional",
        };
        return $"Wire.{method}({from}, \"{field.Name}\", {Reader(type)})";
    }

    private string Write(ProtocolField parameter)
    {
        ProtocolType type = parameter.ValueType;
        string write = Codec(type) is { Length: > 0 } codec
            ? $"Wire.Write{codec}"
            : $"{type.Element}Names.Write";
        return (type.IsList, type.IsOptional && IsValueType(type) && !type.IsList) switch
        {
            (true, _) => $"Wire.WriteList({parameter.Name}, {write})",
            (_, true) => $"{write}({parameter.Name}.Value)",
            _ => $"{write}({parameter.Name})",
        };
    }

    private string Errors()
    {
        SourceWriter s = new(Namespace);
        _ = s.Summary("Why the plugin refused a call.").Line("public enum WarudoErrorCode").Open();
        _ = s.Summary("No reason is known, for example because the plugin did not answer.")
            .Line("None = 0,");
        foreach (ProtocolDeclaration error in table.Of("error"))
        {
            _ = s.Summary(error.Summary)
                .Line($"{SourceWriter.Pascal(error.Name)} = {error.Second},");
        }

        return s.Close().ToString();
    }

    private string Results()
    {
        SourceWriter s = new(Namespace, _usings);
        foreach (ProtocolDeclaration type in table.Of("enum"))
        {
            _ = s.Summary(type.Summary).Line($"public enum {type.Name}").Open();
            foreach (ProtocolField value in type.Fields)
            {
                _ = s.Summary(value.Summary).Line($"{value.Pascal},");
            }

            _ = s.Close();
            EnumNames(s, type);
        }

        foreach (ProtocolDeclaration type in table.Of("record"))
        {
            _ = s.Summary(type.Summary);
            foreach (ProtocolField field in type.Fields)
            {
                _ = s.Param(field.Pascal, field.Summary);
            }

            string fields = string.Join(
                ", ",
                type.Fields.Select(f => $"{TypeName(f.ValueType, isParameter: false)} {f.Pascal}")
            );
            string values = string.Join(", ", type.Fields.Select(f => ReadField(f, "json")));
            _ = s.Line($"public sealed partial record {type.Name}({fields})")
                .Open()
                .Line($"internal static {type.Name} Read(JsonElement json) => new({values});")
                .Close();
        }

        return s.ToString();
    }

    private string Events()
    {
        SourceWriter s = new(Namespace, _usings);
        foreach (ProtocolDeclaration notice in table.Of("event", "notice"))
        {
            _ = s.Summary(notice.Summary)
                .Line($"public sealed class {notice.Second}EventArgs : EventArgs")
                .Open()
                .Line($"internal {notice.Second}EventArgs(JsonElement json)")
                .Open();
            foreach (ProtocolField field in notice.Fields)
            {
                _ = s.Line($"{field.Pascal} = {ReadField(field, "json")};");
            }

            _ = s.Close();
            foreach (ProtocolField field in notice.Fields)
            {
                _ = s.Summary(
                        "Gets "
                            + char.ToLowerInvariant(field.Summary[0])
                            + field.Summary.Substring(1)
                    )
                    .Line(
                        $"public {TypeName(field.ValueType, isParameter: false)} {field.Pascal} {{ get; }}"
                    );
            }

            _ = s.Close();
        }

        return s.ToString();
    }

    private string EventNames()
    {
        SourceWriter s = new(Namespace, _usings);
        _ = s.Summary("The names of the events a client can ask for with its options.")
            .Line("public static class WarudoEventNames")
            .Open();
        foreach (ProtocolDeclaration notice in table.Of("event"))
        {
            _ = s.Summary(notice.Summary)
                .Line($"public const string {notice.Second} = \"{notice.Name}\";");
        }

        string names = string.Join(", ", table.Of("event").Select(static e => e.Second));
        return s.Summary("Gets all of them.")
            .Line($"public static ImmutableArray<string> All {{ get; }} = [{names}];")
            .Close()
            .ToString();
    }

    private string Client()
    {
        SourceWriter s = new(Namespace, _usings);
        _ = s.Line().Line("public sealed partial class WarudoClient").Open();
        _ = s.Line("// The version of the protocol this client speaks.")
            .Line($"private const int ProtocolVersion = {table.Version};");
        foreach (ProtocolDeclaration notice in table.Of("event", "notice"))
        {
            _ = s.Summary($"Occurs when: {notice.Summary}")
                .Line($"public event EventHandler<{notice.Second}EventArgs>? {notice.Second};");
        }

        foreach (ProtocolDeclaration group in table.Of("group"))
        {
            _ = s.Summary(group.Summary)
                .Line($"public {group.Second}Api {group.Second} => field ??= new(this);");
        }

        _ = s.Line().Line("private bool Raise(string name, JsonElement data)").Open();
        _ = s.Line("switch (name)").Open();
        foreach (ProtocolDeclaration notice in table.Of("event", "notice"))
        {
            _ = s.Line($"case \"{notice.Name}\":")
                .Line($"    {notice.Second}?.Invoke(this, new(data));")
                .Line("    return true;");
        }

        return s.Line("default:").Line("    return false;").Close().Close().Close().ToString();
    }

    private string Group(ProtocolDeclaration group)
    {
        SourceWriter s = new(Namespace, _usings);
        _ = s.Summary(group.Summary)
            .Line($"public sealed partial class {group.Second}Api")
            .Open()
            .Line("private readonly WarudoClient _client;")
            .Line()
            .Line($"internal {group.Second}Api(WarudoClient client) => _client = client;");
        foreach (ProtocolDeclaration method in table.Of("method").Where(m => m.Group == group.Name))
        {
            Method(s, method);
        }

        return s.Close().ToString();
    }

    private void Method(SourceWriter s, ProtocolDeclaration method)
    {
        _ = s.Summary(method.Summary);
        foreach (ProtocolField parameter in method.Fields)
        {
            _ = s.Param(parameter.Name, parameter.Summary);
        }

        IEnumerable<string> parameters =
        [
            .. method.Fields.Select(p =>
                $"{TypeName(p.ValueType, isParameter: true)} {p.Name}{(p.ValueType.IsOptional ? " = null" : string.Empty)}"
            ),
            $"{Cancellation} ct = default",
        ];
        string result = method.Result is null
            ? string.Empty
            : $"<{TypeName(method.Result, isParameter: false)}>";
        _ = s.Param("ct", "Cancels the wait for the answer.")
            .Line(
                method.Result is null
                    ? "/// <returns>A task that ends when Warudo has done it.</returns>"
                    : "/// <returns>What Warudo answered.</returns>"
            )
            .Line(
                "/// <exception cref=\"WarudoException\">Warudo refused it, did not answer in time, or is not connected.</exception>"
            )
            .Line($"public Task{result} {method.Action}Async({string.Join(", ", parameters)})")
            .Open();
        foreach (
            ProtocolField parameter in method.Fields.Where(p =>
                !p.ValueType.IsOptional
                && p.ValueType.Element != "json"
                && (p.ValueType.IsList || !IsValueType(p.ValueType))
            )
        )
        {
            _ = s.Line($"ArgumentNullException.ThrowIfNull({parameter.Name});");
        }

        _ = s.Line("JsonObject parameters = [];");
        foreach (ProtocolField parameter in method.Fields)
        {
            string assignment = $"parameters[\"{parameter.Name}\"] = {Write(parameter)};";
            _ = parameter.ValueType.IsOptional
                ? s.Line($"if ({parameter.Name} is not null)").Open().Line(assignment).Close()
                : s.Line(assignment);
        }

        string reader = method.Result switch
        {
            null => "static _ => true",
            { IsList: true } list => $"static json => Wire.ReadList(json, {Reader(list)})",
            { } single => Reader(single),
        };
        _ = s.Line($"return _client.CallAsync(\"{method.Name}\", parameters, {reader}, ct);")
            .Close();
    }
}
