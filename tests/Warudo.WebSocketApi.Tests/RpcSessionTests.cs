#pragma warning disable RS0030 // Warudo's side of the protocol is written with Newtonsoft.Json.
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi.Tests;

/// <summary>What the plugin answers, message by message (JSON-RPC 2.0).</summary>
[TestClass]
public sealed class RpcSessionTests
{
    private const string Token = "secret";

    private readonly FakeApi _api = new();
    private readonly List<(string Method, Exception Exception)> _faults = [];
    private readonly RpcSession _session;

    public RpcSessionTests() =>
        _session = new(new("0.2.0", 2, "0.14.5", "2021.3"), _api, Token, (method, ex) =>
            _faults.Add((method, ex))
        );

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
    [DataRow("")]
    [DataRow("secre")]
    [DataRow("secret!")]
    [DataRow("SECRET")]
    public async Task Pair_WithAnotherToken_IsRefusedAsync(string token)
    {
        await RefusesAsync(RpcErrorCode.Unauthorized, Pairing(token));

        Assert.IsFalse(_session.IsPaired);
    }

    [TestMethod]
    public async Task Pair_WhenThePluginHasNoToken_IsRefusedAsync()
    {
        RpcSession session = new(new("0", 2, "0", "0"), _api, token: "", (_, _) => { });

        _ = await session.HandleAsync(Pairing(""));

        Assert.IsFalse(session.IsPaired);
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
