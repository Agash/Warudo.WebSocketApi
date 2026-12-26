using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Warudo.WebSocketApi.Generators.Protocol;

/// <summary>
/// Turns the protocol's table, <c>warudo-api.txt</c>, into one side of the API. A project says which with
/// <c>WarudoApiSide</c>: <c>Server</c> gives what the plugin implements, <c>Client</c> what applications call.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class WarudoApiGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor _unreadableLine = new(
        "WARUDOGEN001",
        "Unreadable line in the protocol table",
        "This is neither a declaration nor a field; the head of the table shows how they are written",
        "Warudo.WebSocketApi.Generators",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterSourceOutput(TableReader.Files(context, "warudo-api.txt"), Emit);

    private static void Emit(SourceProductionContext context, TableFile file)
    {
        ProtocolTable table = new();
        TableReader.Read(context, file, _unreadableLine, table.Read);
        foreach (
            (string name, string source) in file.Side == "Server"
                ? new ServerSource(table).Files()
                : new ClientSource(table).Files()
        )
        {
            context.AddSource($"{name}.g.cs", SourceText.From(source, Encoding.UTF8));
        }
    }
}
