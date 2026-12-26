namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>An asset type, a node type, an enum or structured data.</summary>
/// <param name="Kind">Which of them, as in the table.</param>
/// <param name="Name">Its name in C#.</param>
/// <param name="Id">Its type id, or the name of its .NET type.</param>
/// <param name="Title">What Warudo's editor calls it.</param>
/// <param name="Category">Where Warudo's editor lists it.</param>
internal sealed record WarudoType(
    string Kind,
    string Name,
    string Id,
    string Title,
    string Category
)
{
    private readonly List<WarudoPort> _ports = [];
    private readonly HashSet<string> _names =
    [
        with(StringComparer.Ordinal),
        Name,
        "Id",
        "Client",
        "TypeId",
        "AssetTypeId",
        "NodeTypeId",
        "ValueType",
        "Outputs",
        "FlowInputs",
        "Raw",
        "Read",
        "Write",
        "WriteInputs",
        "Equals",
        "GetHashCode",
        "GetType",
        "ToString",
    ];

    public IEnumerable<WarudoPort> Ports(string section) => _ports.Where(p => p.Section == section);

    public void Add(string section, string key, string type, string label)
    {
        // An output's name only has to differ from other outputs, and a flow input's from other flow inputs.
        string scope = section is "input" or "trigger" ? string.Empty : section + ".";
        string name = TypeTable.Identifier(key);
        if (_names.Contains(name))
        {
            name += "Value";
        }

        while (!_names.Add(scope + name))
        {
            name += "2";
        }

        _ports.Add(new(section, key, type, label, name));
    }
}
