using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Warudo.Core;
using Warudo.Core.Attributes;
using Warudo.Core.Plugins;
using Warudo.Core.Scenes;
using Warudo.Core.Serializations;
using Warudo.Core.Utils;
using Warudo.Plugins.Core;
using Warudo.WebSocketApi.Nodes;
using WebSocketSharp.Server;

namespace Warudo.WebSocketApi;

/// <summary>
/// Serves the Warudo WebSocket API, so that other applications can read and control the opened scene.
/// </summary>
[PluginType(
    Id = "Agash.WebSocketApi",
    Name = "WebSocket API",
    Description = "Lets other applications read and control the opened scene.",
    Author = "Agash",
    Version = PluginVersion,
    NodeTypes = new[] { typeof(OnWebSocketApiEventNode), typeof(SendWebSocketApiEventNode) }
)]
[SuppressMessage("Design", "CA1051", Justification = "Warudo finds the settings as public fields.")]
public sealed class WebSocketApiPlugin : Plugin
{
    /// <summary>The version of the plugin.</summary>
    public const string PluginVersion = "0.2.0";

    /// <summary>The port it listens on.</summary>
    [DataInput]
    [Label("Port")]
    public int Port = 19071;

    /// <summary>The token an application needs to pair.</summary>
    [DataInput]
    [Label("Pairing token")]
    [Description(
        "Enter it in the application that controls Warudo. Whoever has it can control Warudo."
    )]
    public string Token = string.Empty;

    /// <summary>Whether applications on other computers can connect.</summary>
    [DataInput]
    [Label("Allow other computers")]
    [Description(
        "For an application on another computer in your own network. The connection is not encrypted, so leave this off in a network you share with others."
    )]
    public bool AllowsOtherComputers;

    // All of it is used on Warudo's main thread only.
    private readonly List<ApiConnection> _connections = [];
    private readonly SceneMonitor _monitor;
    private WebSocketServer? _server;
    private (int Port, string Token, bool AllowsOtherComputers) _served;

    /// <summary>Initializes a new instance of the <see cref="WebSocketApiPlugin"/> class.</summary>
    public WebSocketApiPlugin() => _monitor = new SceneMonitor(this);

    internal static WebSocketApiPlugin? Instance { get; private set; }

    /// <summary>Makes another pairing token, which disconnects every application.</summary>
    [Trigger]
    [Label("New pairing token")]
    public void RegenerateToken()
    {
        SetDataInput(
            nameof(Token),
            Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
            broadcast: true
        );

        // Warudo saves the settings of a plugin only with its editor, and the token has to be the same at the next start.
        Context.PluginManager.SavePluginData(this);
    }

    /// <inheritdoc/>
    public override void OnSceneLoaded(Scene scene, SerializedScene serializedScene)
    {
        base.OnSceneLoaded(scene, serializedScene);
        if (scene is not null)
        {
            TemporaryGraphs.RemoveSaved(scene);
            Publish(WarudoEvents.SceneOpened(scene.Name));
        }
    }

    /// <inheritdoc/>
    public override void OnSceneUnloaded(Scene scene)
    {
        foreach (ApiConnection connection in _connections)
        {
            connection.EndWatches();
        }

        base.OnSceneUnloaded(scene);
    }

    /// <inheritdoc/>
    public override void OnUpdate()
    {
        base.OnUpdate();

        // Warudo creates a plugin before it loads its settings, and updates it only afterwards.
        if (string.IsNullOrEmpty(Token))
        {
            RegenerateToken();
        }

        if (_served != (Port, Token, AllowsOtherComputers))
        {
            _served = (Port, Token, AllowsOtherComputers);
            Stop();
            StartAsync(Port, Token, AllowsOtherComputers).Forget();
        }

        _monitor.Update();
    }

    /// <summary>Whether an application is to be sent an event.</summary>
    internal bool IsWanted(string name) => _connections.Exists(c => c.Wants(name));

    /// <summary>Sends an event to every application that subscribed to it.</summary>
    internal void Publish(RpcNotification notification)
    {
        foreach (ApiConnection connection in _connections)
        {
            if (connection.Wants(notification.Name))
            {
                connection.Post(notification.Frame);
            }
        }
    }

    internal void Add(ApiConnection connection) => _connections.Add(connection);

    internal void Remove(ApiConnection connection) => _connections.Remove(connection);

    /// <inheritdoc/>
    protected override void OnCreate()
    {
        base.OnCreate();
        Instance = this;
    }

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        _served = default;
        Stop();
        Instance = null;
        base.OnDestroy();
    }

    [SuppressMessage(
        "Design",
        "CA1031",
        Justification = "Nothing waits for it, and whatever failed, the user is told that the plugin does not listen."
    )]
    private async UniTaskVoid StartAsync(int port, string token, bool allowsOtherComputers)
    {
        try
        {
            CorePlugin core = Context.PluginManager.GetPlugin<CorePlugin>();
            await core.BeforeListenToPort().ConfigureAwait(true);
            if (_served != (port, token, allowsOtherComputers))
            {
                // The settings changed again, or the plugin was removed.
                return;
            }

            // 0.0.0.0 stands for every IPv4 address of the computer.
            string address = allowsOtherComputers
                ? $"ws://0.0.0.0:{port.ToString(CultureInfo.InvariantCulture)}"
                : WebSocketHelpers.CreateLocalHostUri(port);
            PairingGuard pairing = new(token, static () =>
                TimeSpan.FromSeconds(Time.realtimeSinceStartupAsDouble)
            );
            WebSocketServer server = new(address);
            server.AddWebSocketService<ApiConnection>("/", connection =>
                connection.Initialize(this, pairing)
            );
            server.Start();
            _server = server;
            core.AfterListenToPort();
            Debug.Log($"[WebSocketApi] Listening on {address}/");
        }
        catch (Exception ex)
        {
            Log.UserError(
                $"[WebSocketApi] Could not listen on port {port.ToString(CultureInfo.InvariantCulture)}",
                ex
            );
        }
    }

    private void Stop()
    {
        _server?.Stop();
        _server = null;
    }
}
