#:project ../../src/Warudo.Client/Warudo.Client.csproj
#:property GenerateDocumentationFile=false
using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Warudo.Client;
using Warudo.Client.Assets;
using Warudo.Client.Nodes;
using Warudo.Client.Values;

// Tries the API with a running Warudo, and puts back what it changes. Pass the pairing token from the plugin's settings.
await using WarudoClient warudo = new(
    new()
    {
        Token = args is [string token]
            ? token
            : Environment.GetEnvironmentVariable("WARUDO_API_TOKEN") ?? string.Empty,
    }
);
TaskCompletionSource<InputChangedEventArgs> inputChanged = new();
TaskCompletionSource<ExpressionsChangedEventArgs> expressionsChanged = new();
TaskCompletionSource sceneChanged = new();
warudo.InputChanged += (_, e) => inputChanged.TrySetResult(e);
warudo.ExpressionsChanged += (_, e) => expressionsChanged.TrySetResult(e);
warudo.SceneChanged += (_, _) => sceneChanged.TrySetResult();
await warudo.ConnectAsync();
Console.WriteLine($"{warudo.Server}");

SceneInfo scene = await warudo.Scene.GetAsync();
Console.WriteLine(
    $"Scene {scene.Name}: {scene.Assets.Length} assets, {scene.Blueprints.Length} blueprints"
);
Console.WriteLine($"Saved scenes: {(await warudo.Scene.ListAsync()).Length}");
Console.WriteLine(
    $"Types: {(await warudo.Scene.AssetTypesAsync()).Length} of assets, {(await warudo.Scene.NodeTypesAsync()).Length} of nodes"
);
Console.WriteLine($"Plugins: {(await warudo.Plugins.ListAsync()).Length}");
foreach (SceneAsset asset in scene.Assets)
{
    EntityInfo entity = await warudo.Entities.GetAsync(asset.Id);
    Console.WriteLine($"  {asset.TypeTitle} {asset.Name}: {entity.Inputs.Length} data inputs");
}

if (await CameraAsset.FindAsync(warudo) is [CameraAsset camera, ..])
{
    double before = await camera.FieldOfView.GetAsync();
    await camera.FieldOfView.WatchAsync();
    await camera.FieldOfView.SetAsync(before + 5);
    InputChangedEventArgs change = await inputChanged.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Console.WriteLine(
        $"Field of view: {before}, set to {await camera.FieldOfView.GetAsync()}, the event said {change.Value}"
    );
    await camera.FieldOfView.UnwatchAsync();
    await camera.FieldOfView.SetAsync(before);
    Console.WriteLine($"Control mode: {await camera.ControlMode.GetAsync()}");
    Console.WriteLine($"Looks at: {await camera.FocusCharacter.GetAsync()}");
    Console.WriteLine($"Stands at: {await camera.Transform.GetAsync()}");
}

if (await CharacterAsset.FindAsync(warudo) is [CharacterAsset character, ..])
{
    ImmutableArray<string> expressions = await warudo.Characters.ExpressionsAsync(character.Id);
    Console.WriteLine($"Expressions: {string.Join(", ", expressions)}");
    if (expressions is [string expression, ..])
    {
        await warudo.Characters.SetExpressionAsync(character.Id, expression, active: true);
        ExpressionsChangedEventArgs shown = await expressionsChanged.Task.WaitAsync(
            TimeSpan.FromSeconds(5)
        );
        Console.WriteLine($"Now shows: {string.Join(", ", shown.Active)}");
        await warudo.Characters.ExitAllExpressionsAsync(character.Id);
    }

    GameObjectInfo root = await warudo.GameObjects.HierarchyAsync(character.Id);
    Console.WriteLine($"Objects in the character: {WithChildren(root).Count()}");
    if (WithChildren(root).SelectMany(o => o.BlendShapes).FirstOrDefault() is { } blendShape)
    {
        GetCharacterBlendShapeNode read = new() { Character = character, BlendShape = blendShape };
        double weight = (await read.RunAsync(warudo)).OutputValue;
        _ = await new OverrideCharacterBlendShapesNode
        {
            Character = character,
            BlendShapes = ImmutableDictionary<string, double>.Empty.Add(blendShape, 0.5),
        }.RunAsync(warudo);
        await Task.Delay(TimeSpan.FromSeconds(1));
        Console.WriteLine(
            $"Blend shape {blendShape}: {weight}, overridden {(await read.RunAsync(warudo)).OutputValue}"
        );
        _ = await new ResetOverrideCharacterBlendShapesNode { Character = character }.RunAsync(
            warudo
        );
    }
}

Guid blueprint = await warudo.Blueprints.CreateAsync("WebSocket API smoke");
await sceneChanged.Task.WaitAsync(TimeSpan.FromSeconds(5));
Guid first = await new ShowToastNode { Header = "First" }.AddToBlueprintAsync(warudo, blueprint);
Guid second = await new ShowToastNode { Header = "Second" }.AddToBlueprintAsync(
    warudo,
    blueprint,
    400
);
bool isConnected = await warudo.Blueprints.ConnectFlowAsync(
    blueprint,
    first,
    "Exit",
    second,
    ShowToastNode.FlowInputs.Enter
);
JsonObject exported = await warudo.Blueprints.ExportAsync(blueprint);
Guid copy = await warudo.Blueprints.ImportAsync(exported);
Console.WriteLine($"Blueprint {blueprint}, nodes connected: {isConnected}, copy {copy}");
await warudo.Blueprints.RemoveAsync(copy);
await warudo.Blueprints.RemoveAsync(blueprint);
Console.WriteLine(
    $"Blueprint events: {string.Join(", ", await warudo.Blueprints.EventNamesAsync())}"
);

StringContainsNode.Outputs contains = await new StringContainsNode
{
    A = "Hello Warudo",
    B = "warudo",
    IgnoreCase = true,
}.RunAsync(warudo);
Console.WriteLine($"String Contains: {contains.Result}");
PropAsset prop = await PropAsset.AddAsync(warudo, "WebSocket API smoke");
Console.WriteLine($"Prop {prop.Id}, enabled: {await prop.Enabled.GetAsync()}");
await prop.RemoveAsync();
_ = await new ShowToastNode
{
    Header = "WebSocket API",
    Caption = "Everything works",
    Severity = ServerToastSeverity.Success,
}.RunAsync(warudo);
Console.WriteLine("Everything works");

static IEnumerable<GameObjectInfo> WithChildren(GameObjectInfo item) =>
    [item, .. item.Children.SelectMany(WithChildren)];
