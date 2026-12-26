namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>What <c>warudo-types.txt</c> says.</summary>
internal sealed class TypeTable
{
    private readonly List<WarudoType> _types = [];

    private WarudoType Last => _types[_types.Count - 1];

    public static string Identifier(string text)
    {
        string name = new([.. text.Select(static c => char.IsLetterOrDigit(c) ? c : '_')]);
        return name.Length == 0 || char.IsDigit(name[0])
            ? "_" + name
            : char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    public IEnumerable<WarudoType> Of(string kind) => _types.Where(t => t.Kind == kind);

    /// <summary>Takes a line in; false when it says nothing this table knows.</summary>
    public bool Read(string line)
    {
        string[] fields = line.Split('\t');
        switch ((fields.Length, fields[0], fields.Length > 1 ? fields[1] : string.Empty))
        {
            case (5, "asset" or "node", _):
                _types.Add(new(fields[0], Identifier(fields[1]), fields[2], fields[3], fields[4]));
                return true;
            case (3, "enum" or "data", _):
                _types.Add(new(fields[0], fields[1], fields[2], string.Empty, string.Empty));
                return true;
            case (5, "", "input" or "output") when _types.Count > 0:
                Last.Add(fields[1], fields[2], fields[3], fields[4]);
                return true;
            case (4, "", "trigger" or "flowInput" or "flowOutput") when _types.Count > 0:
                Last.Add(fields[1], fields[2], string.Empty, fields[3]);
                return true;
            case (4, "", "value") when _types.Count > 0:
                Last.Add(fields[1], fields[2], fields[3], string.Empty);
                return true;
            default:
                return false;
        }
    }
}
