using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Warudo.Client;

namespace Warudo.WebSocketApi.Tests;

/// <summary>The plugin on this machine: its real session behind a WebSocket, with a fake Warudo.</summary>
internal sealed class FakePlugin : IAsyncDisposable
{
    public const string Token = "pair-me";

    private readonly WebApplication _app;
    private readonly PairingGuard _pairing = new(Token, static () => TimeSpan.Zero);
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<(WebSocket Socket, RpcSession Session)> _connection = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    private FakePlugin()
    {
        WebApplicationBuilder builder = WebApplication.CreateEmptyBuilder(new());
        _ = builder.WebHost.UseKestrelCore().UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _ = _app.UseWebSockets();
        _app.Run(ServeAsync);
    }

    public FakeApi Api { get; } = new();

    public ApiInfo Info { get; init; } =
        new("0.2.0", WarudoApiDispatcher.ProtocolVersion, "0.14.5", "2021.3.45f2");

    /// <summary>Gets a value indicating whether requests stay without an answer.</summary>
    public bool IsSilent { get; init; }

    public Uri Endpoint =>
        new(_app.Urls.Single().Replace("http:", "ws:", StringComparison.Ordinal));

    public static async Task<FakePlugin> StartAsync(
        CancellationToken ct,
        ApiInfo? info = null,
        bool isSilent = false
    )
    {
        FakePlugin plugin = info is null
            ? new() { IsSilent = isSilent }
            : new() { Info = info, IsSilent = isSilent };
        await plugin._app.StartAsync(ct);
        return plugin;
    }

    public async Task<WarudoClient> ConnectAsync(
        CancellationToken ct,
        Action<WarudoClientOptions>? configure = null
    )
    {
        WarudoClientOptions options = new() { Endpoint = Endpoint, Token = Token };
        configure?.Invoke(options);
        WarudoClient client = new(options);
        try
        {
            await client.ConnectAsync(ct);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }

        return client;
    }

    /// <summary>Sends an event as the plugin does: subscribed ones only to who subscribed.</summary>
    public async Task PublishAsync(
        RpcNotification notification,
        CancellationToken ct,
        bool isSubscribable = true
    )
    {
        (_, RpcSession session) = await _connection.Task.WaitAsync(ct);
        if (!isSubscribable || session.Wants(notification.Name))
        {
            await SendAsync(notification.Frame, ct);
        }
    }

    public async Task SendAsync(string frame, CancellationToken ct)
    {
        (WebSocket socket, _) = await _connection.Task.WaitAsync(ct);
        await SendAsync(socket, frame, ct);
    }

    /// <summary>Ends the connection without a close, as a crash of Warudo does.</summary>
    public async Task AbortAsync(CancellationToken ct) =>
        (await _connection.Task.WaitAsync(ct)).Socket.Abort();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _app.DisposeAsync();
        _stop.Dispose();
    }

    private static Task SendAsync(WebSocket socket, string frame, CancellationToken ct) =>
        socket.SendAsync(
            Encoding.UTF8.GetBytes(frame),
            WebSocketMessageType.Text,
            endOfMessage: true,
            ct
        );

    private async Task ServeAsync(HttpContext context)
    {
        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        RpcSession session = new(Info, Api, _pairing, "127.0.0.1", static (_, _) => { });
        _ = _connection.TrySetResult((socket, session));
        try
        {
            await AnswerAsync(socket, session);
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
        {
            // The test ended the connection or is over.
        }
    }

    private async Task AnswerAsync(WebSocket socket, RpcSession session)
    {
        byte[] buffer = new byte[4096];
        ArrayBufferWriter<byte> message = new();
        while (
            await socket.ReceiveAsync(buffer.AsMemory(), _stop.Token)
                is { MessageType: not WebSocketMessageType.Close } part
        )
        {
            message.Write(buffer.AsSpan(0, part.Count));
            if (!part.EndOfMessage)
            {
                continue;
            }

            string frame = Encoding.UTF8.GetString(message.WrittenSpan);
            message.ResetWrittenCount();
            bool isPairing =
                !session.IsPaired || frame.Contains("events.", StringComparison.Ordinal);
            if ((isPairing || !IsSilent) && await session.HandleAsync(frame) is { } answer)
            {
                await SendAsync(socket, answer, _stop.Token);
            }
        }

        await socket.CloseOutputAsync(
            WebSocketCloseStatus.NormalClosure,
            statusDescription: null,
            _stop.Token
        );
    }
}
