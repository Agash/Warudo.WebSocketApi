#pragma warning disable RS0030 // Warudo's side of the protocol is written with Newtonsoft.Json.
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi.Tests;

/// <summary>What the plugin answers, message by message (JSON-RPC 2.0).</summary>
[TestClass]
public sealed class RpcSessionTests
{
    private const string Token = "secret";
    private const string Stranger = "192.168.1.30";

    private readonly FakeApi _api = new();
    private readonly List<(string Method, Exception Exception)> _faults = [];
    private readonly PairingGuard _pairing = new(Token, static () => TimeSpan.Zero);
    private readonly RpcSession _session;

    public RpcSessionTests() => _session = Create();

    [TestMethod]
    public async Task Handle_BeforePairing_RefusesEveryMethodAsync()
    {
        await RefusesAsync(
            RpcErrorCode.Unauthorized,
            """{"jsonrpc":"2.0","id":1,"method":"scene.get"}"""
        );
        await RefusesAsync(
            RpcErrorCode.Unauthorized,
            """{"jsonrpc":"2.0","id":1,"method":"events.subscribe","params":{"events":["scene.opened"]}}"""
        );
        Assert.IsEmpty(_api.Calls);
        Assert.IsFalse(_session.Wants("scene.opened"));
    }

    [TestMethod]
    public async Task Pair_WithAnotherToken_EndsThePairingAsync()
    {
        _ = await PairAsync();

        await RefusesAsync(RpcErrorCode.Unauthorized, Pairing("guess"));

        Assert.IsFalse(_session.IsPaired);
    }

    [TestMethod]
    public async Task Pair_ManyConnectionsGuess_TheirAddressHasToWaitAsync()
    {
        for (int i = 0; i < PairingGuard.AllowedMistakes; i++)
        {
            _ = await Create().HandleAsync(Pairing("guess"));
        }

        await RefusesAsync(RpcErrorCode.TooManyAttempts, Pairing(Token));

        Assert.IsFalse(_session.IsPaired);
    }

    [TestMethod]
    [DataRow("2024-01-02T03:04:05Z")]
    [DataRow("2024-01-02T03:04:05+05:30")]
    [DataRow("2024-01-02T03:04:05.1234567")]
    [DataRow("/Date(1704164645000)/")]
    [DataRow("2024-01-02")]
    public async Task Handle_TextLikeADate_StaysTheTextAsync(string text)
    {
        _ = await PairAsync();
        _ = _api.Answers("Blueprints.FireEventAsync", 1);

        string answer = await AnswerAsync(
            new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = text,
                ["method"] = "blueprint.fireEvent",
                ["params"] = new JObject { ["name"] = text, ["texts"] = new JArray(text) },
            }.ToString()
        );

        object?[] arguments = _api.Took("Blueprints.FireEventAsync");
        Assert.AreEqual(text, arguments[0]);
        Assert.AreSequenceEqual([text], Assert.IsInstanceOfType<string[]>(arguments[1]));
        Assert.Contains($"\"id\":\"{text}\"", answer);
    }

    [TestMethod]
    [DataRow("2024-01-02T03:04:05Z")]
    [DataRow("/Date(1704164645000)/")]
    public async Task Handle_AnyJsonWithATextLikeADate_KeepsItAsync(string text)
    {
        _ = await PairAsync();

        _ = await _session.HandleAsync(
            new JObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = 1,
                ["method"] = "entity.setInput",
                ["params"] = new JObject
                {
                    ["entityId"] = Guid.Empty.ToString(),
                    ["key"] = "Note",
                    ["value"] = new JObject { ["text"] = text },
                },
            }.ToString()
        );

        JToken value = _api.Calls.Single().Arguments.OfType<JToken>().Single();
        Assert.AreEqual(JTokenType.String, Field(value, "text").Type);
        Assert.AreEqual(text, Field(value, "text").Value<string>());
    }

    [TestMethod]
    public async Task Pair_WithTheToken_TellsTheVersionsAsync()
    {
        JObject answer = await HandleAsync(Pairing(Token));

        Assert.AreEqual(
            """{"plugin":"0.2.0","protocol":2,"warudo":"0.14.5","unity":"2021.3"}""",
            Field(answer, "result").ToString(Newtonsoft.Json.Formatting.None)
        );
        Assert.IsTrue(_session.IsPaired);
    }

    [TestMethod]
    public async Task Subscribe_KnownAndUnknownEvents_AnswersWithTheKnownAsync()
    {
        await PairAsync();

        JObject answer = await HandleAsync(
            """{"jsonrpc":"2.0","id":1,"method":"events.subscribe","params":{"events":["scene.opened","made.up","blueprint.event"]}}"""
        );
        _ = await HandleAsync(
            """{"jsonrpc":"2.0","id":2,"method":"events.unsubscribe","params":{"events":["scene.opened"]}}"""
        );

        Assert.AreSequenceEqual(
            ["blueprint.event", "scene.opened"],
            Field(answer, "result").Values<string>()
        );
        Assert.IsTrue(_session.Wants("blueprint.event"));
        Assert.IsFalse(_session.Wants("scene.opened"));
        Assert.IsFalse(_session.Wants("made.up"));
    }

    [TestMethod]
    [DataRow("{", RpcErrorCode.ParseError)]
    [DataRow("", RpcErrorCode.ParseError)]
    [DataRow("{} {}", RpcErrorCode.ParseError)]
    [DataRow("null", RpcErrorCode.InvalidRequest)]
    [DataRow("[]", RpcErrorCode.InvalidRequest)]
    [DataRow("1", RpcErrorCode.InvalidRequest)]
    [DataRow("""{"id":1,"method":"scene.get"}""", RpcErrorCode.InvalidRequest)]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":7}""", RpcErrorCode.InvalidRequest)]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":"no.such"}""", RpcErrorCode.MethodNotFound)]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"scene.open","params":["Stage"]}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow("""{"jsonrpc":"2.0","id":1,"method":"scene.open"}""", RpcErrorCode.InvalidParameters)]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"entity.get","params":{"entityId":"camera"}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"ui.toast","params":{"header":"a","message":"b","severity":"loud"}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"scene.open","params":{"name":5}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.fireEvent","params":{"name":"x","texts":[5]}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.fireEvent","params":{"name":"x","texts":[null]}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.fireEvent","params":{"name":"x","numbers":["1"]}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.fireEvent","params":{"name":"x","numbers":[NaN]}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.fireEvent","params":{"name":"x","numbers":1}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.setEnabled","params":{"blueprintId":"00000000-0000-0000-0000-000000000000","enabled":"true"}}""",
        RpcErrorCode.InvalidParameters
    )]
    [DataRow(
        """{"jsonrpc":"2.0","id":1,"method":"blueprint.setEnabled","params":{"blueprintId":"00000000-0000-0000-0000-000000000000","enabled":1}}""",
        RpcErrorCode.InvalidParameters
    )]
    public async Task Handle_MessageItCannotTake_TellsWhyAsync(string message, RpcErrorCode code)
    {
        await PairAsync();

        await RefusesAsync(code, message);

        Assert.IsEmpty(_api.Calls);
        Assert.IsEmpty(_faults);
    }

    [TestMethod]
    public async Task Handle_MethodFails_AnswersAndReportsAsync()
    {
        await PairAsync();
        InvalidOperationException failure = new("Unity is busy.");
        _ = _api.Fails("Scene.GetAsync", failure);

        await RefusesAsync(
            RpcErrorCode.InternalError,
            """{"jsonrpc":"2.0","id":1,"method":"scene.get"}"""
        );

        Assert.AreEqual(("scene.get", failure), Assert.ContainsSingle(_faults));
    }

    [TestMethod]
    public async Task Handle_Batch_AnswersEachRequestAndNoNotificationAsync()
    {
        await PairAsync();
        _ = _api.Answers("Blueprints.FireEventAsync", 1);

        string answer = await AnswerAsync(
            """
            [
              {"jsonrpc":"2.0","id":"a","method":"blueprint.fireEvent","params":{"name":"x"}},
              {"jsonrpc":"2.0","method":"scene.save"},
              {"jsonrpc":"2.0","id":2,"method":"missing"}
            ]
            """
        );

        var answers = JArray.Parse(answer);
        Assert.AreSequenceEqual(["a", "2"], answers.Select(static a => Field(a, "id").ToString()));
        Assert.AreEqual(1, Field(answers[0], "result").Value<int>());
        Assert.HasCount(2, _api.Calls);
    }

    [TestMethod]
    public async Task Handle_Notification_IsDoneWithoutAnAnswerAsync()
    {
        await PairAsync();

        Assert.IsNull(await _session.HandleAsync("""{"jsonrpc":"2.0","method":"scene.save"}"""));
        Assert.IsNull(await _session.HandleAsync("""{"jsonrpc":"2.0","method":"no.such"}"""));

        _ = _api.Took("Scene.SaveAsync");
    }

    private static string Pairing(string token) =>
        new JObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = 1,
            ["method"] = "auth.pair",
            ["params"] = new JObject { ["token"] = token },
        }.ToString();

    private static JToken Field(JToken json, string name) =>
        json[name] ?? throw new AssertFailedException($"There is no {name} in {json}.");

    private RpcSession Create() =>
        new(new("0.2.0", 2, "0.14.5", "2021.3"), _api, _pairing, Stranger, (method, ex) =>
            _faults.Add((method, ex))
        );

    private Task<string?> PairAsync() => _session.HandleAsync(Pairing(Token));

    private async Task<JObject> HandleAsync(string message) =>
        JObject.Parse(await AnswerAsync(message));

    private async Task<string> AnswerAsync(string message) =>
        await _session.HandleAsync(message) ?? throw new AssertFailedException("No answer.");

    private async Task RefusesAsync(RpcErrorCode code, string message)
    {
        JObject answer = await HandleAsync(message);
        Assert.IsNull(answer["result"]);
        Assert.AreEqual((int)code, Field(Field(answer, "error"), "code").Value<int>());
    }
}
