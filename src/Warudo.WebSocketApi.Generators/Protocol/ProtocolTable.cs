using System.Text.RegularExpressions;

namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>What <c>warudo-api.txt</c> says.</summary>
internal sealed class ProtocolTable
{
    private static readonly Regex _declaration = new(
        @"^(?<kind>protocol|error|enum|record|group|method|session|event|notice) (?<name>[\w.]+)( (?<second>-?\w+))?( -> (?<result>\S+))?( \| (?<summary>.+))?$",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1)
    );

    private static readonly Regex _field = new(
        @"^  ((?<type>\S+) )?(?<name>\w+) \| (?<summary>.+)$",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1)
    );

    private readonly List<ProtocolDeclaration> _declarations = [];

    /// <summary>Gets the version of the protocol.</summary>
    public string Version => Of("protocol").Select(static p => p.Name).FirstOrDefault() ?? "0";

    public IEnumerable<ProtocolDeclaration> Of(params string[] kinds) =>
        _declarations.Where(d => kinds.Contains(d.Kind, StringComparer.Ordinal));

    public bool IsEnum(string type) => Of("enum").Any(e => e.Name == type);

    public bool IsRecord(string type) => Of("record").Any(r => r.Name == type);

    /// <summary>Takes a line in; false when it says nothing this table knows.</summary>
    public bool Read(string line)
    {
        Match field = _field.Match(line);
        if (field.Success)
        {
            string type = field.Groups["type"].Value;
            if (
                _declarations.LastOrDefault() is not { } owner
                || type.Length == 0 != (owner.Kind == "enum")
            )
            {
                return false;
            }

            owner.Fields.Add(
                new(
                    type.Length == 0 ? null : ProtocolType.Parse(type),
                    field.Groups["name"].Value,
                    field.Groups["summary"].Value
                )
            );
            return true;
        }

        Match match = _declaration.Match(line);
        if (match.Success)
        {
            _declarations.Add(
                new(
                    match.Groups["kind"].Value,
                    match.Groups["name"].Value,
                    match.Groups["second"].Value,
                    match.Groups["result"].Success
                        ? ProtocolType.Parse(match.Groups["result"].Value)
                        : null,
                    match.Groups["summary"].Value
                )
            );
        }

        return match.Success;
    }
}
