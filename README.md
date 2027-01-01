# Warudo.WebSocketApi

A [Warudo](https://warudo.app) plugin that serves a JSON-RPC 2.0 API over a WebSocket, and
**Warudo.Client**, the .NET client for it. Streaming and automation tools read and control the opened scene with it:
assets and their data inputs, blueprints, nodes, characters, and the objects inside an asset.

| Package or file | What it is |
| --- | --- |
| `WebSocketApi.warudo` | The plugin. It goes into Warudo's `Warudo_Data/StreamingAssets/Plugins` folder. |
| `Warudo.Client` | The client, for .NET 11 and .NET 10. Works with trimming and Native AOT. |
| `Warudo.Client.DependencyInjection` | `AddWarudoClient` for Microsoft.Extensions.DependencyInjection. |

## Why a plugin

Warudo's own editor connection on port 19053 has a token that changes with every start and is only written to
`Player.log`. It answers commands without saying which one the answer is for, and has no subscriptions. This plugin
pairs once with a token that stays, answers every call with a result or an error, sends events, and does what the
editor connection has no command for: running any node, expressions, blend shapes, materials, watching data inputs, and
events from and to blueprints.

## Connecting

The plugin's settings in Warudo show the port, 19071 by default, and the pairing token.

```csharp
await using WarudoClient warudo = new(new() { Token = token });
await warudo.ConnectAsync();

SceneInfo scene = await warudo.Scene.GetAsync();
Console.WriteLine($"{scene.Name} has {scene.Assets.Length} assets.");
```

`ConnectAsync` pairs and subscribes to the events. A call that Warudo refuses throws a `WarudoException` whose `Code`
says why, `NotFound` or `Unauthorized` for example. When the connection ends, waiting calls fail and `Disconnected` is
raised; `ConnectAsync` connects again.

### Warudo on another computer

The plugin accepts applications on its own computer only. For a setup with two computers:

1. Turn on **Allow other computers** in the plugin's settings in Warudo.
2. Let the firewall of Warudo's computer accept incoming connections on the plugin's TCP port, for private networks only.
3. Connect to that computer: `new() { Endpoint = new("ws://192.168.1.20:19071/"), Token = token }`.

The plugin then listens on every IPv4 address of its computer.

**The connection is not encrypted.** Anyone who can read the network's traffic can read the pairing token with it and
control Warudo, so use it in a network you trust and never forward the port to the internet. Pairing stays required, and
five wrong tokens make an address wait for a minute.

### Dependency injection

```csharp
using Warudo.Client.DependencyInjection;

services.AddWarudoClient(options => options.Token = token);
```

## Assets

There is a class for each of Warudo's 54 asset types, with its data inputs:

```csharp
foreach (CameraAsset camera in await CameraAsset.FindAsync(warudo))
{
    await camera.FieldOfView.SetAsync(40);
    await camera.ControlMode.SetAsync(CameraControlMode.Orbit);
    await camera.Transform.SetAsync(new() { Position = new(0, 1.4f, 2) });
}

PropAsset prop = await PropAsset.AddAsync(warudo, "Confetti cannon");
await prop.Enabled.SetAsync(false);
await prop.RemoveAsync();
```

A data input can also be watched:

```csharp
warudo.InputChanged += (_, e) =>
{
    if (camera.FieldOfView.TryRead(e, out double fieldOfView))
    {
        Console.WriteLine($"The field of view is now {fieldOfView}.");
    }
};
await camera.FieldOfView.WatchAsync();
```

`warudo.Entities` does the same by id and key, for the assets of mods and for data inputs that an asset only has at run
time. Values then have the form Warudo saves them in: numbers and texts as in JSON, an enum as `{"value": 2}`, a
reference to an asset as `{"id": "..."}`, vectors as `{"x": 0, "y": 1, "z": 2}`. For an asset type of a mod you can
write a class like the ones above, by deriving from `WarudoAsset`.

## Nodes and blueprints

Any of Warudo's 530 node types runs by itself, without a blueprint:

```csharp
StringContainsNode.Outputs found = await new StringContainsNode
{
    A = message,
    B = "!raid",
    IgnoreCase = true,
}.RunAsync(warudo);

await new ShowToastNode { Header = "Raid", Severity = ServerToastSeverity.Success }.RunAsync(warudo);
```

A node with a transition ends it when the node goes, so tell `RunAsync` how long to `keep` it. `AddToBlueprintAsync`
puts the same node into a blueprint, and `warudo.Blueprints` creates, connects, exports, imports and switches them.

Blueprints and applications talk through two nodes the plugin adds:

- **On WebSocket API Event** runs when an application fires its event, and puts out the texts and numbers sent along.
- **Send WebSocket API Event** sends an event to the applications.

```csharp
int listeners = await warudo.Blueprints.FireEventAsync("Raid", ["SomeStreamer"], [42]);

warudo.BlueprintEventSent += (_, e) => Console.WriteLine($"{e.Name}: {string.Join(", ", e.Texts)}");
```

## Characters and objects

```csharp
ImmutableArray<string> expressions = await warudo.Characters.ExpressionsAsync(characterId);
await warudo.Characters.SetExpressionAsync(characterId, "Joy", active: true);
warudo.ExpressionsChanged += (_, e) => Console.WriteLine($"Shows {string.Join(", ", e.Active)}");

GameObjectInfo model = await warudo.GameObjects.HierarchyAsync(characterId);
await warudo.GameObjects.SetBlendShapeAsync(characterId, "Face", "Fcl_ALL_Joy", weight: 100);
await warudo.GameObjects.SetMaterialColorAsync(characterId, "Hair", "_BaseColor", new(1, 0.4f, 0.7f));
```

## The protocol

Every method, record and event is described in [`protocol/warudo-api.txt`](protocol/warudo-api.txt). A source generator
writes the plugin's side and the client's from it. For a client in another language it is all there is to know, along
with [JSON-RPC 2.0](https://www.jsonrpc.org/specification): send each message as a text frame, with named parameters,
and pair first.

```json
{"jsonrpc":"2.0","id":1,"method":"auth.pair","params":{"token":"..."}}
{"jsonrpc":"2.0","id":2,"method":"events.subscribe","params":{"events":["scene.changed","blueprint.event"]}}
{"jsonrpc":"2.0","id":3,"method":"blueprint.fireEvent","params":{"name":"Raid","texts":["SomeStreamer"],"numbers":[42]}}
```

An event arrives as a notification with its name and data:

```json
{"jsonrpc":"2.0","method":"event","params":{"name":"scene.changed","data":{"name":"Stage"}}}
```

`warudo.CallAsync` calls a method the client has none for, and `UnknownEventReceived` gets such events.

### Asset and node types

[`schema/warudo-types.txt`](schema/warudo-types.txt) lists Warudo's asset types, node types and values.
`tools/SchemaExport` writes it from the assemblies of an installed Warudo, which does not have to run. Export it again
after an update of Warudo; `--mods` adds the types of installed mods for a build of your own.

```powershell
dotnet run tools/SchemaExport/SchemaExport.cs -- [--warudo <install folder>] [--mods]
```

## Building the plugin

The plugin compiles against Warudo's own assemblies, which may not be passed on, so it builds only where Warudo is
installed. CI builds and tests everything else.

```powershell
./build/package-plugin.ps1 -Install   # packs artifacts/WebSocketApi.warudo and copies it into Warudo
```

`tools/Warudo.ModPacker` packs the mod without Unity and without Warudo's SDK. Worth knowing when you change the plugin:

- **Restart Warudo after replacing the plugin.** Warudo loads new mods while it runs, but not a second build of an
  assembly it has loaded already. It logs nothing about that.
- **Warudo's sandbox for mods rejects an assembly without a message** when it uses `System.IO`,
  `System.Runtime.InteropServices` or `System.Reflection`, which includes `Type.Name`. Its settings name what is denied;
  `System.Net` is not among it.

To try the API with a running Warudo:

```powershell
dotnet run samples/Smoke/Smoke.cs -- <token>
```

## License

MIT
