namespace Warudo.WebSocketApi;

/// <summary>Why a call failed, as a client is told (JSON-RPC 2.0 section 5.1).</summary>
public sealed class RpcException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="RpcException"/> class.</summary>
    public RpcException()
        : this(RpcErrorCode.InternalError, "The call failed.") { }

    /// <summary>Initializes a new instance of the <see cref="RpcException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    public RpcException(string message)
        : this(RpcErrorCode.InternalError, message) { }

    /// <summary>Initializes a new instance of the <see cref="RpcException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public RpcException(string message, Exception innerException)
        : base(message, innerException) => Code = RpcErrorCode.InternalError;

    /// <summary>Initializes a new instance of the <see cref="RpcException"/> class.</summary>
    /// <param name="code">The kind of failure.</param>
    /// <param name="message">What went wrong.</param>
    public RpcException(RpcErrorCode code, string message)
        : base(message) => Code = code;

    /// <summary>Gets the kind of failure.</summary>
    public RpcErrorCode Code { get; }

    /// <summary>Something a call names does not exist.</summary>
    /// <param name="message">What does not exist.</param>
    /// <returns>The exception.</returns>
    public static RpcException NotFound(string message) => new(RpcErrorCode.NotFound, message);

    /// <summary>A parameter is missing or wrong.</summary>
    /// <param name="message">Which, and what it should be.</param>
    /// <returns>The exception.</returns>
    public static RpcException InvalidParameters(string message) =>
        new(RpcErrorCode.InvalidParameters, message);
}
