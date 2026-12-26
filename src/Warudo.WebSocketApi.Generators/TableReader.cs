using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Warudo.WebSocketApi.Generators;

/// <summary>Hands a table to a parser line by line, and reports the lines the parser cannot read.</summary>
internal static class TableReader
{
    /// <summary>The files named <paramref name="name"/> with the side the project is on, <c>Server</c> or <c>Client</c>.</summary>
    public static IncrementalValuesProvider<TableFile> Files(
        IncrementalGeneratorInitializationContext context,
        string name
    ) =>
        context
            .AdditionalTextsProvider.Where(file =>
                file.Path.EndsWith(name, StringComparison.OrdinalIgnoreCase)
            )
            .Select(
                static (file, ct) => (file.Path, Text: file.GetText(ct)?.ToString() ?? string.Empty)
            )
            .Combine(
                context.AnalyzerConfigOptionsProvider.Select(
                    static (options, _) =>
                        options.GlobalOptions.TryGetValue(
                            "build_property.WarudoApiSide",
                            out string? side
                        )
                            ? side
                            : string.Empty
                )
            )
            .Select(static (file, _) => new TableFile(file.Left.Path, file.Left.Text, file.Right));

    /// <summary>Reads every line that is not blank or a comment.</summary>
    /// <param name="context">Where unreadable lines are reported.</param>
    /// <param name="file">The table.</param>
    /// <param name="unreadable">The diagnostic for an unreadable line.</param>
    /// <param name="read">Reads a line; false when it cannot.</param>
    public static void Read(
        SourceProductionContext context,
        TableFile file,
        DiagnosticDescriptor unreadable,
        Func<string, bool> read
    )
    {
        var text = SourceText.From(file.Text, Encoding.UTF8);
        foreach (TextLine line in text.Lines)
        {
            string content = line.ToString();
            if (!string.IsNullOrWhiteSpace(content) && content[0] != '#' && !read(content))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        unreadable,
                        Location.Create(
                            file.Path,
                            line.Span,
                            text.Lines.GetLinePositionSpan(line.Span)
                        )
                    )
                );
            }
        }
    }
}
