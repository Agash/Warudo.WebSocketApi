#pragma warning disable RS0030 // Warudo's side of the protocol is written with Newtonsoft.Json.
using System.Numerics;
using System.Text.Json.Nodes;
using Newtonsoft.Json.Linq;
using Warudo.Client;
using Warudo.Client.Values;

namespace Warudo.WebSocketApi.Tests;

/// <summary>Both generated sides together: what the client is given arrives in the plugin, and the other way round.</summary>
[TestClass]
public sealed class ProtocolTests(TestContext testContext)
{
    private static readonly Guid _asset = Guid.NewGuid();
    private static readonly Guid _other = Guid.NewGuid();

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Scene_WithItsAssets_ArrivesAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        DateTimeOffset saved = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        _ = plugin
            .Api.Answers(
                "Scene.GetAsync",
                new SceneInfo(
                    "Stage",
                    [new(_asset, "Kamera 1", "type", "Kamera", active: true)],
                    [new(_other, "Alerts", enabled: false)]
                )
            )
            .Answers<SavedScene[]>(
                "Scene.ListAsync",
                [new("Stage", saved.ToUnixTimeMilliseconds())]
            )
            .Answers("Scene.SelectionAsync", new SceneSelection(_asset, blueprintId: null))
            .Answers<AssetTypeInfo[]>(
                "Scene.AssetTypesAsync",
                [new("type", "Camera", category: null, singleton: true)]
            );

        Client.SceneInfo scene = await client.Scene.GetAsync(Ct);

        Assert.AreEqual("Stage", scene.Name);
        Assert.AreEqual(
            new Client.SceneAsset(_asset, "Kamera 1", "type", "Kamera", Active: true),
            Assert.ContainsSingle(scene.Assets)
        );
        Assert.AreEqual(
            new Client.SceneBlueprint(_other, "Alerts", Enabled: false),
            Assert.ContainsSingle(scene.Blueprints)
        );
        Assert.AreEqual(
            new Client.SavedScene("Stage", saved),
            Assert.ContainsSingle(await client.Scene.ListAsync(Ct))
        );
        Assert.AreEqual(
            new Client.SceneSelection(_asset, BlueprintId: null),
            await client.Scene.SelectionAsync(Ct)
        );
        Assert.AreEqual(
            new Client.AssetTypeInfo("type", "Camera", Category: null, Singleton: true),
            Assert.ContainsSingle(await client.Scene.AssetTypesAsync(Ct))
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Entity_WithEveryKindOfValue_ArrivesAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin
            .Api.Answers(
                "Entities.GetAsync",
                new EntityInfo(
                    _asset,
                    "type",
                    "Camera",
                    "Kamera 1",
                    [
                        new("FieldOfView", "Field of view", "System.Single", 35.5),
                        new("Focus", "Focus", "CharacterAsset", JValue.CreateNull()),
                    ],
                    ["Reset"]
                )
            )
            .Answers<JToken>("Entities.GetInputAsync", JValue.CreateNull());

        Client.EntityInfo entity = await client.Entities.GetAsync(_asset, Ct);

        Assert.AreEqual("Kamera 1", entity.Name);
        Assert.AreEqual(35.5, entity.Inputs[0].Value.GetDouble());
        Assert.AreEqual(System.Text.Json.JsonValueKind.Null, entity.Inputs[1].Value.ValueKind);
        Assert.AreSequenceEqual(["Reset"], entity.Triggers);
        Assert.AreEqual(
            System.Text.Json.JsonValueKind.Null,
            (await client.Entities.GetInputAsync(_asset, "Focus", Ct)).ValueKind
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Hierarchy_ObjectsInObjects_ArriveAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin.Api.Answers(
            "GameObjects.HierarchyAsync",
            new GameObjectInfo(
                "Model",
                "",
                active: true,
                [],
                [],
                [new("Face", "Face", active: false, ["Joy"], ["Skin"], [])]
            )
        );

        Client.GameObjectInfo root = await client.GameObjects.HierarchyAsync(_asset, 3, Ct);

        Client.GameObjectInfo face = Assert.ContainsSingle(root.Children);
        Assert.AreEqual("Face", face.Path);
        Assert.IsFalse(face.Active);
        Assert.AreSequenceEqual(["Joy"], face.BlendShapes);
        Assert.AreSequenceEqual([_asset, 3], plugin.Api.Took("GameObjects.HierarchyAsync"));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Parameters_OfEveryType_ArriveAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        FakeApi api = plugin
            .Api.Answers("Blueprints.FireEventAsync", 2)
            .Answers("Assets.AddAsync", _other);

        await client.GameObjects.SetMaterialColorAsync(
            _asset,
            "Face",
            "_BaseColor",
            new WarudoColor(1, 0.5f, 0),
            ct: Ct
        );
        await client.GameObjects.SetMaterialVectorAsync(
            _asset,
            "Face",
            "_Offset",
            new Vector4(1, 2, 3, 4),
            1,
            Ct
        );
        await client.Characters.SetExpressionAsync(_asset, "Joy", active: true, ct: Ct);
        await client.Ui.ToastAsync("Raid", "42", Client.ToastSeverity.Warning, 2.5, Ct);
        await client.Entities.WatchAsync(_asset, ["A", "B"], Ct);
        int fired = await client.Blueprints.FireEventAsync("wave", ["hello"], [2.5], Ct);
        Guid added = await client.Assets.AddAsync("type", ct: Ct);

        AssertColor(api.Took("GameObjects.SetMaterialColorAsync"), [1, 0.5, 0, 1], index: null);
        AssertColor(api.Took("GameObjects.SetMaterialVectorAsync"), [1, 2, 3, 4], index: 1);
        Assert.AreSequenceEqual(
            [_asset, "Joy", true, null],
            api.Took("Characters.SetExpressionAsync")
        );
        Assert.AreSequenceEqual(
            ["Raid", "42", ToastSeverity.Warning, 2.5],
            api.Took("Ui.ToastAsync")
        );
        Assert.AreSequenceEqual(["A", "B"], api.Took<string[]>("Entities.WatchAsync", 1));
        object?[] wave = api.Took("Blueprints.FireEventAsync");
        Assert.AreSequenceEqual(["hello"], Assert.IsInstanceOfType<string[]>(wave[1]));
        Assert.AreSequenceEqual([2.5], Assert.IsInstanceOfType<double[]>(wave[2]));
        Assert.AreEqual(2, fired);
        Assert.AreEqual(_other, added);
        Assert.AreSequenceEqual(["type", null], api.Took("Assets.AddAsync"));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Exported_AndImported_StaysTheSameAsync()
    {
        const string Exported =
            """{"id":"x","dataInputs":{"A":{"value":"1.0"}},"when":"2026-12-26T10:00:00Z"}""";
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        await using Newtonsoft.Json.JsonTextReader reader = new(new StringReader(Exported))
        {
            DateParseHandling = Newtonsoft.Json.DateParseHandling.None,
        };
        _ = plugin
            .Api.Answers("Assets.ExportAsync", await JObject.LoadAsync(reader, Ct))
            .Answers("Assets.ImportAsync", _other);

        JsonObject asset = await client.Assets.ExportAsync(_asset, Ct);
        _ = await client.Assets.ImportAsync(asset, Ct);

        Assert.AreEqual(Exported, asset.ToJsonString());
        _ = plugin.Api.Took("Assets.ExportAsync");
        JObject imported = plugin.Api.Took<JObject>("Assets.ImportAsync", 0);
        Assert.AreEqual(Exported, imported.ToString(Newtonsoft.Json.Formatting.None));
    }

    private static void AssertColor(object?[] arguments, double[] expected, int? index)
    {
        Assert.AreSequenceEqual(expected, Assert.IsInstanceOfType<double[]>(arguments[3]));
        Assert.AreEqual(index, arguments[4]);
    }
}
