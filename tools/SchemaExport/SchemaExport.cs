#:package System.Reflection.MetadataLoadContext
#:property GenerateDocumentationFile=false
#:property PublishAot=false
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

// Reads the asset and node types a Warudo install declares from the [AssetType] and [NodeType] attributes and their
// [DataInput], [DataOutput], [FlowInput], [FlowOutput] and [Trigger] members, with the enums and structured data their
// ports use, and writes schema/warudo-types.txt for Warudo.Client's generator. It reads metadata only; Warudo need not
// run. Installed mods are included with --mods; the committed table describes Warudo itself.
//
//   dotnet run tools/SchemaExport/SchemaExport.cs -- [--warudo <install folder>] [--mods] [--out schema/warudo-types.txt]

string warudo = Arg("--warudo") ?? @"C:\Program Files (x86)\Steam\steamapps\common\Warudo";
string output = Arg("--out") ?? Path.Combine("schema", "warudo-types.txt");
string data = Path.Combine(warudo, "Warudo_Data");
string managed = Path.Combine(data, "Managed");
if (!File.Exists(Path.Combine(managed, "Warudo.Core.dll")))
{
    Console.Error.WriteLine($"Warudo is not installed at {warudo}; pass --warudo.");
    return 2;
}

string modDir = Directory.CreateTempSubdirectory("warudo-mods").FullName;

// Warudo's own types live in Warudo.Core and every assembly that references it (Assembly-CSharp holds the built-in
// trackers and receivers).
List<string> sources = [.. Directory.GetFiles(managed, "*.dll").Where(DeclaresWarudoTypes)];
if (args.Contains("--mods"))
{
    string[] folders =
    [
        Path.Combine(data, "StreamingAssets", "Plugins"),
        Path.GetFullPath(Path.Combine(warudo, "..", "..", "workshop", "content", "2079120")),
    ];
    foreach (
        string mod in folders
            .Where(Directory.Exists)
            .SelectMany(static d =>
                Directory.EnumerateFiles(d, "*.warudo", SearchOption.AllDirectories)
            )
    )
    {
        sources.AddRange(ExtractAssemblies(mod, modDir));
    }
}

string[] resolve =
[
    .. Directory.GetFiles(managed, "*.dll"),
    .. sources,
    .. Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"),
];
MetadataLoadContext context = new(
    new PathAssemblyResolver(resolve.DistinctBy(Path.GetFileName)),
    "netstandard"
);
Type[] declared =
[
    .. sources
        .Distinct()
        .Select(context.LoadFromAssemblyPath)
        .SelectMany(TypesOf)
        .Where(static t => !t.IsAbstract),
];
string unity = System
    .Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(warudo, "Warudo.exe"))
    .ProductVersion
    ?? "unknown";
SchemaTable table = new(Texts(Path.Combine(data, "StreamingAssets", "Localizations")));
string text = table.Write(unity, declared);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
await File.WriteAllTextAsync(output, text);
Console.WriteLine($"Wrote {output} from {sources.Count} assemblies.");
context.Dispose();
Directory.Delete(modDir, recursive: true);
return 0;

string? Arg(string name) =>
    Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;

// Warudo's labels and titles are keys of its localization files.
static Dictionary<string, string> Texts(string folder)
{
    Dictionary<string, string> texts = new(StringComparer.Ordinal);
    foreach (string file in Directory.GetFiles(folder, "*.json"))
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
        if (document.RootElement.TryGetProperty("en", out JsonElement english))
        {
            foreach (JsonProperty entry in english.EnumerateObject())
            {
                _ = texts.TryAdd(entry.Name, entry.Value.ToString());
            }
        }
    }

    return texts;
}

static IEnumerable<Type> TypesOf(Assembly assembly)
{
    try
    {
        return assembly.GetTypes().OrderBy(static t => t.FullName, StringComparer.Ordinal);
    }
    catch (ReflectionTypeLoadException ex)
    {
        // A mod type whose base lives in an assembly that is not installed is skipped; the rest still export.
        Console.Error.WriteLine(
            $"{assembly.GetName().Name}: {ex.LoaderExceptions.Length} types could not be read and are skipped."
        );
        return ex.Types.OfType<Type>().OrderBy(static t => t.FullName, StringComparer.Ordinal);
    }
}

static bool DeclaresWarudoTypes(string path)
{
    try
    {
        using PEReader pe = new(File.OpenRead(path));
        if (!pe.HasMetadata)
        {
            return false;
        }

        MetadataReader metadata = pe.GetMetadataReader();
        return Path.GetFileName(path) == "Warudo.Core.dll"
            || metadata.AssemblyReferences.Any(h =>
                metadata.GetString(metadata.GetAssemblyReference(h).Name) == "Warudo.Core"
            );
    }
    catch (BadImageFormatException)
    {
        // Native libraries sit in the same folder; they declare nothing.
        return false;
    }
}

// A mod carries its assemblies inside the .warudo file: a header of 12 bytes, then a zip.
static IEnumerable<string> ExtractAssemblies(string mod, string into)
{
    byte[] file = File.ReadAllBytes(mod);
    using ZipArchive zip = new(new MemoryStream(file, 12, file.Length - 12));
    if (zip.GetEntry("assemblymodules.dat") is not { } entry)
    {
        yield break;
    }

    using BinaryReader reader = new(entry.Open(), Encoding.UTF8);
    uint count = reader.ReadUInt32();
    for (uint i = 0; i < count; i++)
    {
        _ = reader.ReadString();
        _ = reader.ReadString();
        uint flags = reader.ReadUInt32();
        byte[] image = reader.ReadBytes(reader.ReadInt32());
        if ((flags & 2) != 0)
        {
            _ = reader.ReadBytes(reader.ReadInt32());
        }

        string path = Path.Combine(into, $"{Path.GetFileNameWithoutExtension(mod)}.{i}.dll");
        File.WriteAllBytes(path, image);
        yield return path;
    }
}

/// <summary>Writes the table. Enums and structured data get their names as the ports that use them are met.</summary>
internal sealed class SchemaTable(Dictionary<string, string> texts)
{
    private const BindingFlags Members =
        BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.DeclaredOnly;

    // Two types of the API itself, and one that Warudo has twice, so that both say whose they are.
    private readonly HashSet<string> _names = new(StringComparer.Ordinal)
    {
        "ToastSeverity",
        "WarudoColor",
        "TonemappingMode",
    };
    private readonly Dictionary<string, string> _nameOf = new(StringComparer.Ordinal);
    private readonly Queue<Type> _shared = new();
    private readonly StringBuilder _text = new();

    public string Write(string unity, Type[] types)
    {
        _text.Append(
            $"""
            # The asset and node types of Warudo with the enums and structured data they use, exported by tools/SchemaExport
            # (Unity {unity}). Columns are separated by tabs, and the indented lines belong to the type above them:
            #
            #   asset|node  <class> <type id> <title> <category>
            #   enum|data   <name> <.NET type>
            #     input|output                  <key> <type> <label>
            #     trigger|flowInput|flowOutput  <key> <label>
            #     value                         <name> <number>
            #
            # Types: bool, int, long, number, string, vector2, vector3, vector4, quaternion, color, asset:<class>,
            # enum:<name>, data:<name>, numbers (numbers by name), json (anything else), and <type>[] for an array of one.

            """.ReplaceLineEndings("\n")
        );
        foreach ((string kind, string attribute) in Kinds())
        {
            foreach (Type type in types)
            {
                if (Attribute(type, attribute) is { } declared)
                {
                    Line(
                        0,
                        kind,
                        type.Name,
                        Named(declared, "Id"),
                        English(Named(declared, "Title")),
                        English(Named(declared, "Category"))
                    );
                    Ports(type);
                }
            }
        }

        StringBuilder enums = new();
        while (_shared.TryDequeue(out Type? type))
        {
            if (!type.IsEnum)
            {
                Line(0, "data", _nameOf[type.ToString()], type.ToString());
                Ports(type);
                continue;
            }

            enums.Append(
                CultureInfo.InvariantCulture,
                $"enum\t{_nameOf[type.ToString()]}\t{type}\n"
            );
            foreach (FieldInfo value in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                enums.Append(
                    CultureInfo.InvariantCulture,
                    $"\tvalue\t{value.Name}\t{Convert.ToInt64(value.GetRawConstantValue(), CultureInfo.InvariantCulture)}\n"
                );
            }
        }

        return _text.Append(enums).ToString();
    }

    private static (string Kind, string Attribute)[] Kinds() =>
        [("asset", "AssetTypeAttribute"), ("node", "NodeTypeAttribute")];

    // Base types first, so ports read in the order Warudo shows them.
    private static IEnumerable<MemberInfo> MembersOf(Type type)
    {
        List<Type> chain = [];
        for (
            Type? t = type;
            t is not null && t.Namespace?.StartsWith("System", StringComparison.Ordinal) != true;
            t = t.BaseType
        )
        {
            chain.Insert(0, t);
        }

        return
        [
            .. chain.SelectMany(static t => t.GetFields(Members)),
            .. chain.SelectMany(static t => t.GetMethods(Members)),
        ];
    }

    private void Line(int depth, params string?[] fields) =>
        _text
            .Append('\t', depth)
            .AppendJoin(
                '\t',
                fields.Select(static f =>
                    f?.Replace('\t', ' ').Replace('\n', ' ').Trim() ?? string.Empty
                )
            )
            .Append('\n');

    private void Ports(Type type)
    {
        MemberInfo[] members = [.. MembersOf(type)];

        // A mixin is a part that several types share, such as what attaches a prop to a bone. Its ports count as the type's.
        members =
        [
            .. members,
            .. members
                .OfType<FieldInfo>()
                .Where(static f => Attribute(f, "MixinAttribute") is not null)
                .SelectMany(static f => MembersOf(f.FieldType)),
        ];
        foreach (
            string section in (string[])["input", "output", "flowInput", "flowOutput", "trigger"]
        )
        {
            string attribute = section switch
            {
                "input" => "DataInputAttribute",
                "output" => "DataOutputAttribute",
                "flowInput" => "FlowInputAttribute",
                "flowOutput" => "FlowOutputAttribute",
                _ => "TriggerAttribute",
            };

            // An override repeats the port of the method it overrides.
            foreach (
                MemberInfo member in members
                    .Where(m => Attribute(m, attribute) is not null)
                    .DistinctBy(static m => m.Name)
            )
            {
                string? label = English(Label(member));
                if (section is "input" or "output")
                {
                    Type port = member is FieldInfo field
                        ? field.FieldType
                        : ((MethodInfo)member).ReturnType;
                    Line(1, section, member.Name, PortType(port), label);
                }
                else
                {
                    Line(1, section, member.Name, label);
                }
            }
        }
    }

    private string PortType(Type type) =>
        type.ToString() switch
        {
            "System.Boolean" => "bool",
            "System.Int32" => "int",
            "System.Int64" => "long",
            "System.Single" or "System.Double" => "number",
            "System.String" => "string",
            "UnityEngine.Vector2" => "vector2",
            "UnityEngine.Vector3" => "vector3",
            "UnityEngine.Vector4" => "vector4",
            "UnityEngine.Quaternion" => "quaternion",
            "UnityEngine.Color" => "color",
            "System.Collections.Generic.Dictionary`2[System.String,System.Single]" => "numbers",
            _ when type.IsArray => PortType(type.GetElementType()!) is not "json" and var element
                ? element + "[]"
                : "json",
            _ when type.IsEnum => "enum:" + Name(type),
            _ when DerivesFrom(type, "Warudo.Core.Scenes.Asset") => "asset:" + type.Name,
            _ when DerivesFrom(type, "Warudo.Core.Data.StructuredData") => "data:" + Name(type),
            _ => "json",
        };

    // A type's own name; a nested one says whose it is, and a name that is taken says its namespace.
    private string Name(Type type)
    {
        if (_nameOf.TryGetValue(type.ToString(), out string? known))
        {
            return known;
        }

        string name = Simple(type);
        if (type.DeclaringType is { } owner)
        {
            string stem = Stem(owner);
            name = name.StartsWith(stem, StringComparison.Ordinal) ? name : stem + name;
        }

        name = string.Concat(type.GetGenericArguments().Select(Stem)) + name;
        if (!_names.Add(name))
        {
            name = type.Namespace![(type.Namespace!.LastIndexOf('.') + 1)..] + name;
            if (!_names.Add(name))
            {
                throw new InvalidOperationException($"Two types are called {name}: {type}.");
            }
        }

        _nameOf[type.ToString()] = name;
        _shared.Enqueue(type);
        return name;
    }

    private static string Simple(Type type) => type.Name.Split('`')[0];

    private static string Stem(Type type)
    {
        string name = Simple(type);
        string? suffix = ((string[])["Asset", "Node", "Data"]).FirstOrDefault(name.EndsWith);
        return suffix is null ? name : name[..^suffix.Length];
    }

    private string? English(string? key) =>
        key is not null && texts.TryGetValue(key, out string? text) ? text : key;

    private static CustomAttributeData? Attribute(MemberInfo member, string name) =>
        member
            .GetCustomAttributesData()
            .FirstOrDefault(a =>
                a.AttributeType.Namespace == "Warudo.Core.Attributes"
                && a.AttributeType.Name == name
            );

    private static string? Named(CustomAttributeData attribute, string name) =>
        attribute
            .NamedArguments.FirstOrDefault(a => a.MemberName == name)
            .TypedValue.Value?.ToString();

    private static string? Label(MemberInfo member) =>
        Attribute(member, "LabelAttribute")
            is { ConstructorArguments: [{ Value: string label }, ..] }
            ? label
            : null;

    private static bool DerivesFrom(Type type, string baseName)
    {
        for (Type? t = type; t is not null; t = t.BaseType)
        {
            if (t.FullName == baseName)
            {
                return true;
            }
        }

        return false;
    }
}
