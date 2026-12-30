using System.Diagnostics.CodeAnalysis;
using Warudo.Core.Attributes;
using Warudo.Core.Graphs;

namespace Warudo.WebSocketApi.Nodes;

/// <summary>Sends an event to every application that subscribed to blueprint events.</summary>
[NodeType(
    Id = "c41e9d27-8b35-4f60-a2d8-1f7b5e9c0a46",
    Title = "Send WebSocket API Event",
    Category = "WebSocket API"
)]
[SuppressMessage("Design", "CA1051", Justification = "Warudo finds the ports as public fields.")]
public sealed class SendWebSocketApiEventNode : Node
{
    /// <summary>The name of the event.</summary>
    [DataInput]
    [Label("Event name")]
    public string EventName = "MyEvent";

    /// <summary>The first text to send.</summary>
    [DataInput]
    [Label("Text 1")]
    public string Text1 = string.Empty;

    /// <summary>The second text to send.</summary>
    [DataInput]
    [Label("Text 2")]
    public string Text2 = string.Empty;

    /// <summary>The third text to send.</summary>
    [DataInput]
    [Label("Text 3")]
    public string Text3 = string.Empty;

    /// <summary>The first number to send.</summary>
    [DataInput]
    [Label("Number 1")]
    public float Number1;

    /// <summary>The second number to send.</summary>
    [DataInput]
    [Label("Number 2")]
    public float Number2;

    /// <summary>The third number to send.</summary>
    [DataInput]
    [Label("Number 3")]
    public float Number3;

    /// <summary>Texts to send after the first three.</summary>
    [DataInput]
    [Label("More texts")]
    public string[] MoreTexts = [];

    /// <summary>Numbers to send after the first three.</summary>
    [DataInput]
    [Label("More numbers")]
    public float[] MoreNumbers = [];

    /// <summary>Continues once the event is sent.</summary>
    [FlowOutput]
    public Continuation? Exit;

    /// <summary>Sends the event.</summary>
    /// <returns>Where the flow continues.</returns>
    [FlowInput]
    public Continuation? Enter()
    {
        WebSocketApiPlugin.Instance?.Publish(
            WarudoEvents.BlueprintEventSent(
                EventName ?? string.Empty,
                [
                    Text1 ?? string.Empty,
                    Text2 ?? string.Empty,
                    Text3 ?? string.Empty,
                    .. MoreTexts?.Select(static t => t ?? string.Empty) ?? [],
                ],
                [Number1, Number2, Number3, .. MoreNumbers?.Select(static n => (double)n) ?? []]
            )
        );
        return Exit;
    }
}
