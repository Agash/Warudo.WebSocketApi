using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Warudo.WebSocketApi.Generators.Types;

/// <summary>
/// Turns the table of Warudo's asset and node types, <c>warudo-types.txt</c>, into a class for each of them, and into
/// the enums and records their values have.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class WarudoTypesGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor _unreadableLine = new(
        "WARUDOGEN002",
        "Unreadable line in the table of types",
        "This is neither a type nor a port; the head of the table shows how they are written",
        "Warudo.WebSocketApi.Generators",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterSourceOutput(TableReader.Files(context, "warudo-types.txt"), Emit);

    private static void Emit(SourceProductionContext context, TableFile file)
    {
        TypeTable table = new();
        TableReader.Read(context, file, _unreadableLine, table.Read);
        Add(context, "Enums", ValueSource.Enums(table.Of("enum")));
        foreach (WarudoType type in table.Of("data"))
        {
            Add(context, "Values." + type.Name, ValueSource.Data(type));
        }

        foreach (WarudoType type in table.Of("asset"))
        {
            Add(context, "Assets." + type.Name, AssetSource.Class(type));
        }

        foreach (WarudoType type in table.Of("node"))
        {
            Add(context, "Nodes." + type.Name, NodeSource.Class(type));
        }
    }

    private static void Add(SourceProductionContext context, string name, string source) =>
        context.AddSource($"{name}.g.cs", SourceText.From(source, Encoding.UTF8));
}
