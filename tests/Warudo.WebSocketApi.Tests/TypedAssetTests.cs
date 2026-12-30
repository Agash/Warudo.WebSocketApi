#pragma warning disable RS0030 // Warudo's side of the protocol is written with Newtonsoft.Json.
using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using Newtonsoft.Json.Linq;
using Warudo.Client;
using Warudo.Client.Assets;
using Warudo.Client.Nodes;
using Warudo.Client.Values;

namespace Warudo.WebSocketApi.Tests;

/// <summary>The classes for Warudo's assets and nodes, whose values have the form Warudo saves them in.</summary>
[TestClass]
public sealed class TypedAssetTests(TestContext testContext)
{
    private static readonly Guid _id = Guid.NewGuid();

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Inputs_Set_AreInWarudosFormAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        CameraAsset camera = new(client, _id);
        var character = Guid.NewGuid();

        await camera.FieldOfView.SetAsync(40, Ct);
        await camera.ControlMode.SetAsync(CameraControlMode.Orbit, Ct);
        await camera.FocusCharacter.SetAsync(new CharacterAsset(client, character), Ct);
        await camera.FocusCharacter.SetAsync(default, Ct);
        await camera.ChromaKeyColor.SetAsync(new(0, 1, 0), Ct);
        await camera.Transform.SetAsync(new() { Position = new Vector3(1, 2, 3) }, Ct);

        AssertSet(plugin, "FieldOfView", "40");
        AssertSet(plugin, "ControlMode", """{"value":2}""");
        AssertSet(plugin, "FocusCharacter", $$"""{"id":"{{character}}","name":null}""");
        AssertSet(plugin, "FocusCharacter", "null");
        AssertSet(plugin, "ChromaKeyColor", """{"r":0,"g":1,"b":0,"a":1}""");
        AssertSet(
            plugin,
            "Transform",
            """{"dataInputs":{"Position":{"value":"{\"x\":1,\"y\":2,\"z\":3}"}}}"""
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Inputs_Read_AreTypedAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        CameraAsset camera = new(client, _id);

        Assert.AreEqual(35.5, await ReadAsync(plugin, camera.FieldOfView, "35.5"));
        Assert.AreEqual(
            CameraControlMode.Orbit,
            await ReadAsync(
                plugin,
                camera.ControlMode,
                """{"label":"Orbit Character","value":2,"description":null,"icon":null}"""
            )
        );
        Assert.AreEqual(
            new AssetReference(_id, "Fox"),
            await ReadAsync(plugin, camera.FocusCharacter, $$"""{"name":"Fox","id":"{{_id}}"}""")
        );
        Assert.IsTrue((await ReadAsync(plugin, camera.FocusCharacter, "null")).IsNone);
        TransformData transform = await ReadAsync(
            plugin,
            camera.Transform,
            """{"id":"a","dataInputs":{"Rotation":{"value":"{\"x\":0.0,\"y\":180.0,\"z\":0.0}"}}}"""
        );
        Assert.AreEqual(new Vector3(0, 180, 0), transform.Rotation);
        Assert.IsNull(transform.Position);
        _ = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            ReadAsync(plugin, camera.FieldOfView, "\"wide\"")
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Input_WatchedAndChanged_IsReadFromTheEventAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        CameraAsset camera = new(client, _id);
        CameraAsset other = new(client, Guid.NewGuid());
        TaskCompletionSource<Client.InputChangedEventArgs> changed = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        client.InputChanged += (_, e) => changed.SetResult(e);

        await camera.FieldOfView.WatchAsync(Ct);
        await plugin.PublishAsync(
            WarudoEvents.InputChanged(_id, "FieldOfView", 50),
            Ct,
            isSubscribable: false
        );
        Client.InputChangedEventArgs change = await changed.Task.WaitAsync(Ct);

        Assert.IsTrue(camera.FieldOfView.TryRead(change, out double fieldOfView));
        Assert.AreEqual(50, fieldOfView);
        Assert.IsFalse(other.FieldOfView.TryRead(change, out _));
        Assert.IsFalse(camera.NearClipPlane.TryRead(change, out _));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Assets_AddedAndFound_AreOfTheirTypeAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin
            .Api.Answers("Assets.AddAsync", _id)
            .Answers(
                "Scene.GetAsync",
                new SceneInfo(
                    "Stage",
                    [
                        new(_id, "Fox", CharacterAsset.AssetTypeId, "Character", active: true),
                        new(Guid.NewGuid(), "Hat", PropAsset.AssetTypeId, "Prop", active: true),
                    ],
                    []
                )
            );

        PropAsset prop = await PropAsset.AddAsync(client, "Hat", Ct);
        ImmutableArray<CharacterAsset> characters = await CharacterAsset.FindAsync(client, Ct);

        Assert.AreEqual(_id, prop.Id);
        Assert.AreSequenceEqual([PropAsset.AssetTypeId, "Hat"], plugin.Api.Took("Assets.AddAsync"));
        Assert.AreEqual(_id, Assert.ContainsSingle(characters).Id);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Node_Run_SendsWhatIsSetAndReadsItsOutputsAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin.Api.Answers<JToken>("Nodes.RunAsync", new JObject { ["Result"] = true });

        StringContainsNode.Outputs found = await new StringContainsNode
        {
            A = "Hello",
            B = "ell",
        }.RunAsync(client, ct: Ct);
        _ = await new ShowToastNode { Header = "Hi" }.RunAsync(
            client,
            keep: TimeSpan.FromSeconds(2),
            ct: Ct
        );

        Assert.IsTrue(found.Result);
        object?[] data = plugin.Api.Took("Nodes.RunAsync");
        Assert.AreEqual(StringContainsNode.NodeTypeId, data[0]);
        Assert.AreEqual(
            """{"A":"Hello","B":"ell"}""",
            Assert.IsInstanceOfType<JObject>(data[1]).ToString(Newtonsoft.Json.Formatting.None)
        );
        Assert.IsNull(data[2]);
        Assert.IsNull(data[3]);
        object?[] flow = plugin.Api.Took("Nodes.RunAsync");
        Assert.AreEqual(ShowToastNode.FlowInputs.Enter, flow[2]);
        Assert.AreEqual(2.0, flow[3]);
    }

    [TestMethod]
    public void BlendShapeWeights_ByName_AreReadAndWritten()
    {
        const string Json = """{"Joy":0.5}""";

        ImmutableDictionary<string, double> weights = WarudoValues.Numbers.Read(
            JsonElement.Parse(Json)
        );

        Assert.AreEqual(0.5, weights["Joy"]);
        Assert.AreEqual(
            Json,
            WarudoValues.Numbers.Write(weights) is { } json ? json.ToJsonString() : null
        );
    }

    private static void AssertSet(FakePlugin plugin, string key, string json)
    {
        object?[] arguments = plugin.Api.Took("Entities.SetInputAsync");
        Assert.AreEqual(_id, arguments[0]);
        Assert.AreEqual(key, arguments[1]);
        Assert.IsTrue(
            JToken.DeepEquals(JToken.Parse(json), Assert.IsInstanceOfType<JToken>(arguments[2])),
            $"{key} is {arguments[2]}"
        );
    }

    private Task<T> ReadAsync<T>(FakePlugin plugin, WarudoInput<T> input, string json)
    {
        _ = plugin.Api.Answers("Entities.GetInputAsync", JToken.Parse(json));
        return input.GetAsync(Ct);
    }
}
