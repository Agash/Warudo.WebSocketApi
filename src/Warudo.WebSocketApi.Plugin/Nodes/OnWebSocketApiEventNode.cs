using System.Diagnostics.CodeAnalysis;
using Warudo.Core.Attributes;
using Warudo.Core.Graphs;

namespace Warudo.WebSocketApi.Nodes;

/// <summary>Runs when an application fires the event with the name set here.</summary>
[NodeType(
    Id = "5b8f6f3a-2d1e-4c7b-9a54-6e1f0c2d3a71",
    Title = "On WebSocket API Event",
    Category = "WebSocket API"
)]
[SuppressMessage("Design", "CA1051", Justification = "Warudo finds the ports as public fields.")]
public sealed class OnWebSocketApiEventNode : Node
{
    /// <summary>The name of the event.</summary>
    [DataInput]
    [Label("Event name")]
    public string EventName = "MyEvent";

    /// <summary>Continues when the event arrives.</summary>
    [FlowOutput]
    public Continuation? Exit;

    private string[] _texts = [];
    private float[] _numbers = [];

    /// <summary>The first text of the event.</summary>
    /// <returns>The text, or an empty one.</returns>
    [DataOutput]
    [Label("Text 1")]
    public string Text1() => _texts.ElementAtOrDefault(0) ?? string.Empty;

    /// <summary>The second text of the event.</summary>
    /// <returns>The text, or an empty one.</returns>
    [DataOutput]
    [Label("Text 2")]
    public string Text2() => _texts.ElementAtOrDefault(1) ?? string.Empty;

    /// <summary>The third text of the event.</summary>
    /// <returns>The text, or an empty one.</returns>
    [DataOutput]
    [Label("Text 3")]
    public string Text3() => _texts.ElementAtOrDefault(2) ?? string.Empty;

    /// <summary>The first number of the event.</summary>
    /// <returns>The number, or zero.</returns>
    [DataOutput]
    [Label("Number 1")]
    public float Number1() => _numbers.ElementAtOrDefault(0);

    /// <summary>The second number of the event.</summary>
    /// <returns>The number, or zero.</returns>
    [DataOutput]
    [Label("Number 2")]
    public float Number2() => _numbers.ElementAtOrDefault(1);

    /// <summary>The third number of the event.</summary>
    /// <returns>The number, or zero.</returns>
    [DataOutput]
    [Label("Number 3")]
    public float Number3() => _numbers.ElementAtOrDefault(2);

    /// <summary>All texts of the event.</summary>
    /// <returns>The texts.</returns>
    [DataOutput]
    [Label("All texts")]
    public string[] Texts() => _texts;

    /// <summary>All numbers of the event.</summary>
    /// <returns>The numbers.</returns>
    [DataOutput]
    [Label("All numbers")]
    public float[] Numbers() => _numbers;

    internal void Fire(string[] texts, double[] numbers)
    {
        _texts = texts;
        _numbers = [.. numbers.Select(static n => (float)n)];
        InvokeFlow(nameof(Exit));
    }
}
