#pragma warning disable RS0030 // Warudo's side of the protocol is written with Newtonsoft.Json.
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Warudo.Client;
using Warudo.Client.DependencyInjection;

namespace Warudo.WebSocketApi.Tests;

/// <summary>The connection: pairing, events, and how it ends.</summary>
[TestClass]
public sealed class WarudoClientTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Connect_WithTheToken_KnowsTheVersionsAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);

        await client.ConnectAsync(Ct);

        Assert.IsTrue(client.IsConnected);
        Assert.AreEqual(new Client.ApiInfo("0.2.0", 2, "0.14.5", "2021.3.45f2"), client.Server);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Connect_WithTheWrongToken_IsRefusedAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);

        WarudoException error = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            plugin.ConnectAsync(Ct, static options => options.Token = "guess")
        );

        Assert.AreEqual(WarudoErrorCode.Unauthorized, error.Code);
        Assert.AreEqual("auth.pair", error.Method);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    [DataRow(1, "Update the plugin")]
    [DataRow(3, "Update the application")]
    public async Task Connect_ToAnotherProtocol_SaysWhatToUpdateAsync(int protocol, string advice)
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(
            Ct,
            new ApiInfo("9.9", protocol, "0.14.5", "2021.3")
        );
        await using WarudoClient client = new(
            new() { Endpoint = plugin.Endpoint, Token = FakePlugin.Token }
        );

        WarudoException error = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            client.ConnectAsync(Ct)
        );

        Assert.Contains(advice, error.Message);
        Assert.AreEqual(protocol, error.PluginProtocol);
        Assert.IsNotNull(client.Server);
        Assert.AreEqual("9.9", client.Server.Plugin);
        Assert.IsFalse(client.IsConnected);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Connect_NothingListens_SaysSoAsync()
    {
        await using WarudoClient client = new(new() { Endpoint = new("ws://127.0.0.1:1/") });

        WarudoException error = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            client.ConnectAsync(Ct)
        );

        Assert.Contains("127.0.0.1:1", error.Message);
        Assert.IsFalse(client.IsConnected);
        _ = await Assert.ThrowsExactlyAsync<WarudoException>(() => client.Scene.GetAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Events_Sent_AreRaisedTypedAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        var character = Guid.NewGuid();
        List<string> raised = [];
        TaskCompletionSource last = new(TaskCreationOptions.RunContinuationsAsynchronously);
        client.SceneOpened += (_, e) => raised.Add($"opened {e.Name}");
        client.SceneChanged += (_, e) => raised.Add($"changed {e.Name}");
        client.BlueprintEventSent += (_, e) =>
            raised.Add(
                $"{e.Name} {string.Join('+', e.Texts)} {e.Numbers.Sum().ToString(CultureInfo.InvariantCulture)}"
            );
        client.ExpressionsChanged += (_, e) =>
            raised.Add($"{e.CharacterId == character} {string.Join('+', e.Active)}");
        client.InputChanged += (_, e) => raised.Add($"{e.Key} {e.Value.GetRawText()}");
        client.UnknownEventReceived += (_, e) =>
        {
            raised.Add($"unknown {e.Name}");
            last.SetResult();
        };

        // A key twice: neither of the two scenes is reported.
        await plugin.SendAsync(
            """{"method":"event","params":{"name":"scene.opened","data":{"name":"One","name":"Two"}}}""",
            Ct
        );
        await plugin.PublishAsync(WarudoEvents.SceneOpened("Stage"), Ct);
        await plugin.PublishAsync(WarudoEvents.SceneChanged("Stage"), Ct);
        await plugin.PublishAsync(WarudoEvents.BlueprintEventSent("hit", ["a", "b"], [1, 2]), Ct);
        await plugin.PublishAsync(WarudoEvents.ExpressionsChanged(character, ["Joy"]), Ct);
        await plugin.PublishAsync(
            WarudoEvents.InputChanged(character, "Scale", 1.5),
            Ct,
            isSubscribable: false
        );
        await plugin.SendAsync(
            """{"jsonrpc":"2.0","method":"event","params":{"name":"new.thing","data":{}}}""",
            Ct
        );
        await last.Task.WaitAsync(Ct);

        Assert.AreSequenceEqual(
            [
                "opened Stage",
                "changed Stage",
                "hit a+b 3",
                "True Joy",
                "Scale 1.5",
                "unknown new.thing",
            ],
            raised
        );
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Events_OnlySome_LeavesTheOthersOutAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct, static options =>
            options.Events = [WarudoEventNames.SceneOpened]
        );
        TaskCompletionSource opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool hasChanged = false;
        client.SceneChanged += (_, _) => hasChanged = true;
        client.SceneOpened += (_, _) => opened.SetResult();

        await plugin.PublishAsync(WarudoEvents.SceneChanged("Stage"), Ct);
        await plugin.PublishAsync(WarudoEvents.SceneOpened("Stage"), Ct);
        await opened.Task.WaitAsync(Ct);

        Assert.IsFalse(hasChanged);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Events_UnreadableOrWithAFailingHandler_LeaveTheConnectionAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin.Api.Answers("Blueprints.FireEventAsync", 3);
        client.SceneOpened += static (_, _) => throw new InvalidOperationException("Handler");

        await plugin.SendAsync("no json", Ct);
        await plugin.SendAsync("""{"method":"event","params":{}}""", Ct);
        await plugin.SendAsync(
            """{"method":"event","params":{"name":"scene.changed","data":{"name":1}}}""",
            Ct
        );
        await plugin.PublishAsync(WarudoEvents.SceneOpened("Stage"), Ct);

        Assert.AreEqual(3, await client.Blueprints.FireEventAsync("wave", ct: Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Call_Refused_CarriesTheReasonAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin.Api.Fails("Scene.OpenAsync", RpcException.NotFound("There is no such scene."));

        WarudoException missing = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            client.Scene.OpenAsync("Stage", Ct)
        );
        WarudoException unknown = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            client.CallAsync("future.method", ct: Ct)
        );

        Assert.AreEqual(WarudoErrorCode.NotFound, missing.Code);
        Assert.AreEqual("scene.open", missing.Method);
        Assert.Contains("There is no such scene.", missing.Message);
        Assert.AreEqual(WarudoErrorCode.MethodNotFound, unknown.Code);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Call_AnyMethod_GivesTheRawResultAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        _ = plugin.Api.Answers("Blueprints.EventNamesAsync", (string[])["wave"]);

        JsonElement names = await client.CallAsync("blueprint.eventNames", ct: Ct);

        Assert.AreEqual("""["wave"]""", names.GetRawText());
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Call_NoAnswer_EndsAfterTheTimeoutAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct, isSilent: true);
        await using WarudoClient client = await plugin.ConnectAsync(Ct, static options =>
            options.RequestTimeout = TimeSpan.FromSeconds(1)
        );

        WarudoException error = await Assert.ThrowsExactlyAsync<WarudoException>(() =>
            client.Scene.SaveAsync(Ct)
        );

        Assert.IsInstanceOfType<TimeoutException>(error.InnerException);
        Assert.AreEqual("scene.save", error.Method);
        Assert.IsTrue(client.IsConnected);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task WarudoEnds_WaitingCallsFailAndItConnectsAgainAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct, isSilent: true);
        await using WarudoClient client = await plugin.ConnectAsync(Ct);
        TaskCompletionSource disconnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        client.Disconnected += (_, _) => disconnected.TrySetResult();
        Task saving = client.Scene.SaveAsync(Ct);

        await plugin.AbortAsync(Ct);

        _ = await Assert.ThrowsExactlyAsync<WarudoException>(() => saving);
        await disconnected.Task.WaitAsync(Ct);
        Assert.IsFalse(client.IsConnected);
        await client.ConnectAsync(Ct);
        Assert.IsTrue(client.IsConnected);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task Disconnect_ThenDispose_RefusesCallsAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        WarudoClient client = await plugin.ConnectAsync(Ct);

        await client.DisconnectAsync(Ct);
        _ = await Assert.ThrowsExactlyAsync<WarudoException>(() => client.Scene.SaveAsync(Ct));

        await client.DisposeAsync();
        _ = await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() =>
            client.Scene.SaveAsync(Ct)
        );
        _ = await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => client.ConnectAsync(Ct));
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task AddWarudoClient_Configured_IsOneClientWithTheOptionsAsync()
    {
        await using FakePlugin plugin = await FakePlugin.StartAsync(Ct);
        await using ServiceProvider services = new ServiceCollection()
            .AddWarudoClient(options =>
            {
                options.Endpoint = plugin.Endpoint;
                options.Token = FakePlugin.Token;
            })
            .BuildServiceProvider();

        WarudoClient client = services.GetRequiredService<WarudoClient>();
        await client.ConnectAsync(Ct);

        Assert.IsTrue(client.IsConnected);
        Assert.AreSame(client, services.GetRequiredService<WarudoClient>());
    }
}
