using System.Buffers;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

namespace Warudo.Client.Internal;

/// <summary>One connection to the plugin, from its opening to its end: sends JSON-RPC requests, and matches the answers.</summary>
internal sealed partial class WarudoConnection : IAsyncDisposable
{
    private const int ReadSize = 4096;

    private static readonly TimeSpan _closeTimeout = TimeSpan.FromSeconds(2);
    private static readonly JsonDocumentOptions _strict = new()
    {
        AllowDuplicateProperties = false,
    };

    private readonly ClientWebSocket _socket;
    private readonly WarudoClientOptions _options;
    private readonly ILogger _logger;
    private readonly Action<string, JsonElement> _onEvent;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _waiting = new();

    [SuppressMessage(
        "Usage",
        "CA2213",
        Justification = "Holds nothing to free while its wait handle is unused, and a send may still release it."
    )]
    private readonly SemaphoreSlim _sending = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private long _lastId;
    private volatile bool _hasEnded;

    private WarudoConnection(
        ClientWebSocket socket,
        WarudoClientOptions options,
        ILogger logger,
        Action<string, JsonElement> onEvent
    )
    {
        _socket = socket;
        _options = options;
        _logger = logger;
        _onEvent = onEvent;
        Completion = Task.Run(ReceiveAsync, CancellationToken.None);
    }

    /// <summary>Gets a task that ends when the connection does, whichever side ended it. It never fails.</summary>
    public Task Completion { get; }

    public static async Task<WarudoConnection> OpenAsync(
        WarudoClientOptions options,
        ILogger logger,
        Action<string, JsonElement> onEvent,
        CancellationToken ct
    )
    {
        ClientWebSocket socket = new();
        try
        {
            await socket.ConnectAsync(options.Endpoint, ct).ConfigureAwait(false);
            return new(socket, options, logger, onEvent);
        }
        catch (WebSocketException ex)
        {
            socket.Dispose();
            throw new WarudoException(
                $"Could not connect to Warudo at {options.Endpoint.AbsoluteUri}. Is it running, with the WebSocket API plugin installed?",
                ex
            );
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public async Task<T> CallAsync<T>(
        string method,
        JsonObject parameters,
        Func<JsonElement, T> read,
        CancellationToken ct
    )
    {
        long id = Interlocked.Increment(ref _lastId);
        TaskCompletionSource<JsonElement> waiting = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        _waiting[id] = waiting;
        try
        {
            if (_hasEnded)
            {
                throw Closed(cause: null);
            }

            JsonObject request = new()
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method,
                ["params"] = parameters,
            };
            await WriteAsync(Encoding.UTF8.GetBytes(request.ToJsonString()), ct)
                .ConfigureAwait(false);
            JsonElement answer = await waiting
                .Task.WaitAsync(_options.RequestTimeout, _options.TimeProvider, ct)
                .ConfigureAwait(false);
            return Read(method, answer, read);
        }
        catch (TimeoutException ex)
        {
            throw new WarudoException(
                $"Warudo did not answer '{method}' within {_options.RequestTimeout.TotalSeconds.ToString(CultureInfo.InvariantCulture)} seconds.",
                ex
            )
            {
                Method = method,
            };
        }
        finally
        {
            _ = _waiting.TryRemove(id, out _);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseOutputAsync().ConfigureAwait(false);
        await _stop.CancelAsync().ConfigureAwait(false);
        await Completion.ConfigureAwait(false);
        _socket.Dispose();
        _stop.Dispose();
    }

    private static T Read<T>(string method, JsonElement answer, Func<JsonElement, T> read)
    {
        try
        {
            return answer.TryGetProperty("error", out JsonElement error)
                ? throw new WarudoException(
                    $"Warudo refused '{method}': {Wire.Required(error, "message", Wire.ReadText)}"
                )
                {
                    Method = method,
                    Code = (WarudoErrorCode)Wire.Required(error, "code", Wire.ReadInteger),
                }
                : Wire.Required(answer, "result", read);
        }
        catch (Exception ex)
            when (ex is JsonException or InvalidOperationException or FormatException)
        {
            throw new WarudoException($"Warudo answered '{method}' in an unknown form.", ex)
            {
                Method = method,
            };
        }
    }

    private static WarudoException Closed(Exception? cause) =>
        cause is null
            ? new("The connection to Warudo closed before it answered.")
            : new("The connection to Warudo is closed.", cause);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "The connection to Warudo was lost."
    )]
    private static partial void LogConnectionLost(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Warudo sent a message that cannot be read. It is ignored."
    )]
    private static partial void LogUnreadable(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Debug,
        Message = "The connection to Warudo ended without a proper close."
    )]
    private static partial void LogCloseFailed(ILogger logger, Exception exception);

    private async Task WriteAsync(ReadOnlyMemory<byte> request, CancellationToken ct)
    {
        await _sending.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Canceling a send that has begun would end the whole connection, so only the wait before it is canceled.
            await _socket
                .SendAsync(request, WebSocketMessageType.Text, endOfMessage: true, _stop.Token)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
            when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            throw Closed(ex);
        }
        finally
        {
            _ = _sending.Release();
        }
    }

    private async Task CloseOutputAsync()
    {
        // Only this side's half of the close: an application that never answers must not hold the caller
        // (RFC 6455 section 7.1.1 lets a client end the connection once it has sent its Close frame).
        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            using CancellationTokenSource timeout = new(_closeTimeout, _options.TimeProvider);
            try
            {
                await _socket
                    .CloseOutputAsync(
                        WebSocketCloseStatus.NormalClosure,
                        statusDescription: null,
                        timeout.Token
                    )
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
            {
                LogCloseFailed(_logger, ex);
            }
        }
    }

    private async Task ReceiveAsync()
    {
        // One buffer for all messages. A stream per message (WebSocketStream) would be no faster: the kind of a message
        // is read before its content, so all of it has to be in memory.
        ArrayBufferWriter<byte> message = new();
        try
        {
            while (
                await _socket
                    .ReceiveAsync(message.GetMemory(ReadSize), _stop.Token)
                    .ConfigureAwait(false)
                    is { MessageType: not WebSocketMessageType.Close } part
            )
            {
                message.Advance(part.Count);
                if (part.EndOfMessage)
                {
                    Dispatch(message.WrittenSpan);
                    message.ResetWrittenCount();
                }
            }

            await CloseOutputAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Deliberately not logged: the client was closed.
        }
        catch (WebSocketException ex)
        {
            LogConnectionLost(_logger, ex);
        }
        finally
        {
            // Set before the waiting calls are failed: a call that comes later sees it and fails itself.
            _hasEnded = true;
            foreach (TaskCompletionSource<JsonElement> waiting in _waiting.Values)
            {
                _ = waiting.TrySetException(Closed(cause: null));
            }
        }
    }

    private void Dispatch(ReadOnlySpan<byte> message)
    {
        try
        {
            var json = JsonElement.Parse(message, _strict);
            if (json.TryGetProperty("method", out _))
            {
                JsonElement parameters = Wire.Required(json, "params", Wire.ReadJson);
                _onEvent(
                    Wire.Required(parameters, "name", Wire.ReadText),
                    Wire.Required(parameters, "data", Wire.ReadJson)
                );
            }
            else if (
                _waiting.TryGetValue(
                    Wire.Required(json, "id", Wire.ReadLongInteger),
                    out TaskCompletionSource<JsonElement>? waiting
                )
            )
            {
                _ = waiting.TrySetResult(json);
            }
        }
        catch (Exception ex)
            when (ex is JsonException or InvalidOperationException or FormatException)
        {
            LogUnreadable(_logger, ex);
        }
    }
}
