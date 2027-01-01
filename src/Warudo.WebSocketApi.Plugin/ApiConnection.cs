using Cysharp.Threading.Tasks;
using UnityEngine;
using Warudo.WebSocketApi.Api;
using WebSocketSharp;
using WebSocketSharp.Server;

namespace Warudo.WebSocketApi;

/// <summary>
/// The connection of one application. The WebSocket server calls it on threads of its own; everything it does with Warudo
/// happens on the main thread.
/// </summary>
internal sealed class ApiConnection : WebSocketBehavior
{
    private readonly Queue<string> _toSend = new();
    private WebSocketApiPlugin? _plugin;
    private PairingGuard? _pairing;
    private EntityWatches? _watches;
    private RpcSession? _session;
    private bool _isSending;

    public void Initialize(WebSocketApiPlugin plugin, PairingGuard pairing)
    {
        _plugin = plugin;
        _pairing = pairing;
    }

    public bool Wants(string name) => _session?.Wants(name) == true;

    public void EndWatches() => _watches?.Clear();

    /// <summary>
    /// Sends a message, unless the application has disconnected. Messages go out one after the other, since the server
    /// would send those that overlap in any order, and without holding up Warudo's main thread.
    /// </summary>
    public void Post(string frame)
    {
        lock (_toSend)
        {
            _toSend.Enqueue(frame);
            if (_isSending)
            {
                return;
            }

            _isSending = true;
        }

        SendNext();
    }

    protected override void OnOpen()
    {
        if (_plugin is not { } plugin || _pairing is not { } pairing)
        {
            return;
        }

        _watches = new EntityWatches(plugin, this);
        _session = new RpcSession(
            new ApiInfo(
                WebSocketApiPlugin.PluginVersion,
                WarudoApiDispatcher.ProtocolVersion,
                Application.version,
                Application.unityVersion
            ),
            new WarudoApi(_watches),
            pairing,
            Context.UserEndPoint.Address.ToString(),
            static (method, ex) => Debug.LogError($"[WebSocketApi] {method} failed: {ex}")
        );
        UniTask.Post(() => plugin.Add(this));
    }

    protected override void OnClose(CloseEventArgs e) =>
        UniTask.Post(() =>
        {
            _plugin?.Remove(this);
            EndWatches();
        });

    // Messages are text. Without one the session answers that it cannot read it.
    protected override void OnMessage(MessageEventArgs e) =>
        HandleAsync(e.IsText ? e.Data : string.Empty).Forget();

    private async UniTaskVoid HandleAsync(string frame)
    {
        await UniTask.SwitchToMainThread();
        if (
            _session is not null
            && await _session.HandleAsync(frame).ConfigureAwait(true) is { } answer
        )
        {
            Post(answer);
        }
    }

    private void SendNext()
    {
        string frame;
        lock (_toSend)
        {
            if (ConnectionState != WebSocketState.Open)
            {
                _toSend.Clear();
            }

            if (!_toSend.TryDequeue(out frame))
            {
                _isSending = false;
                return;
            }
        }

        SendAsync(frame, _ => SendNext());
    }
}
