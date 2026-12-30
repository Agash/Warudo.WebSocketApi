#pragma warning disable RS0030 // Newtonsoft.Json is what Warudo's sandbox offers; System.Text.Json is not in it.
using System.Diagnostics.CodeAnalysis;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Warudo.WebSocketApi;

/// <summary>
/// The JSON-RPC 2.0 side of one connection: pairs it, keeps what it subscribed to, and answers its requests. It knows
/// nothing of the WebSocket and of Warudo.
/// </summary>
/// <remarks>
/// Everything runs on Warudo's main thread, where Unity's objects can be used. The awaits return to it, so that the rest of
/// a batch is there as well after a request that took a while.
/// </remarks>
/// <param name="info">What a client is told once it has paired.</param>
/// <param name="api">What answers the methods for this connection.</param>
/// <param name="token">The pairing token.</param>
/// <param name="onFault">Told when a method failed in a way it did not expect.</param>
[SuppressMessage(
    "Design",
    "CA1031",
    Justification = "Warudo can throw anything, and the client has to get an answer."
)]
public sealed class RpcSession(
    ApiInfo info,
    IWarudoApi api,
    string token,
    Action<string, Exception> onFault
)
{
    private readonly HashSet<string> _events = [with(StringComparer.Ordinal)];

    /// <summary>Gets a value indicating whether the client has presented the pairing token.</summary>
    public bool IsPaired { get; private set; }

    /// <summary>Whether the client is to be sent an event.</summary>
    /// <param name="name">The event's name.</param>
    /// <returns>Whether it is paired and subscribed.</returns>
    public bool Wants(string name) => IsPaired && _events.Contains(name);

    /// <summary>Answers a message with a request, a notification, or a batch of them.</summary>
    /// <param name="frame">The message.</param>
    /// <returns>The answer, or null when there is none to give.</returns>
    public async Task<string?> HandleAsync(string frame)
    {
        JToken message;
        try
        {
            message = JToken.Parse(frame);
        }
        catch (JsonException ex)
        {
            return Error(id: null, RpcErrorCode.ParseError, ex.Message).ToString(Formatting.None);
        }

        if (message is not JArray { Count: > 0 } batch)
        {
            return (await AnswerAsync(message).ConfigureAwait(true))?.ToString(Formatting.None);
        }

        JArray answers = [];
        foreach (JToken request in batch)
        {
            if (await AnswerAsync(request).ConfigureAwait(true) is { } answer)
            {
                answers.Add(answer);
            }
        }

        return answers.Count == 0 ? null : answers.ToString(Formatting.None);
    }

    private static JObject Error(JToken? id, RpcErrorCode code, string message) =>
        new()
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id ?? JValue.CreateNull(),
            ["error"] = new JObject { ["code"] = (int)code, ["message"] = message },
        };

    // Takes the same time wherever the texts differ, so that the time does not tell how much of a guess is right.
    private static bool AreSame(string expected, string given)
    {
        int difference = expected.Length ^ given.Length;
        for (int i = 0; i < given.Length; i++)
        {
            difference |= given[i] ^ (i < expected.Length ? expected[i] : 0);
        }

        return difference == 0 && expected.Length > 0;
    }

    private async Task<JObject?> AnswerAsync(JToken message)
    {
        if (
            message is not JObject request
            || request["jsonrpc"] is not JValue { Value: "2.0" }
            || request["method"] is not JValue { Value: string method }
        )
        {
            return Error(
                id: null,
                RpcErrorCode.InvalidRequest,
                "This is not a JSON-RPC 2.0 request."
            );
        }

        // A request without an id is a notification, which gets no answer (section 4.1).
        JToken? id = request["id"];
        try
        {
            JToken? result = await CallAsync(method, request["params"]).ConfigureAwait(true);
            return id is null
                ? null
                : new JObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = id,
                    ["result"] = result ?? JValue.CreateNull(),
                };
        }
        catch (RpcException ex)
        {
            return id is null ? null : Error(id, ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            // Whatever failed in Warudo, the client gets an answer and does not wait.
            onFault(method, ex);
            return id is null ? null : Error(id, RpcErrorCode.InternalError, ex.Message);
        }
    }

    private async Task<JToken?> CallAsync(string method, JToken? given)
    {
        JObject? parameters = given switch
        {
            null or { Type: JTokenType.Null } => null,
            JObject named => named,
            _ => throw RpcException.InvalidParameters("The parameters have to be named."),
        };
        if (method == "auth.pair")
        {
            IsPaired = AreSame(token, RpcParameters.Required<string>(parameters, "token"));
            return IsPaired
                ? info.ToJson()
                : throw new RpcException(
                    RpcErrorCode.Unauthorized,
                    "The pairing token is wrong. The plugin's settings in Warudo show it."
                );
        }

        if (!IsPaired)
        {
            throw new RpcException(
                RpcErrorCode.Unauthorized,
                "Pair first, with auth.pair and the token that the plugin's settings in Warudo show."
            );
        }

        switch (method)
        {
            case "events.subscribe":
                _events.UnionWith(RpcParameters.Required<string[]>(parameters, "events"));
                _events.IntersectWith(WarudoEvents.Subscribable);
                return new JArray(_events.OrderBy(static e => e, StringComparer.Ordinal));
            case "events.unsubscribe":
                _events.ExceptWith(RpcParameters.Required<string[]>(parameters, "events"));
                return null;
            default:
                return await WarudoApiDispatcher
                    .DispatchAsync(api, method, parameters)
                    .ConfigureAwait(true);
        }
    }
}
