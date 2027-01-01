namespace Warudo.Client;

/// <summary>Warudo refused a call, did not answer it, or could not be reached.</summary>
public sealed class WarudoException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="WarudoException"/> class.</summary>
    public WarudoException() { }

    /// <summary>Initializes a new instance of the <see cref="WarudoException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    public WarudoException(string message)
        : base(message) { }

    /// <summary>Initializes a new instance of the <see cref="WarudoException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public WarudoException(string message, Exception innerException)
        : base(message, innerException) { }

    /// <summary>Gets the method that was called, or null when none was.</summary>
    public string? Method { get; init; }

    /// <summary>Gets why the plugin refused the call, or <see cref="WarudoErrorCode.None"/> when it did not answer.</summary>
    public WarudoErrorCode Code { get; init; }

    /// <summary>
    /// Gets the version of the protocol the plugin speaks, when connecting failed because it is not
    /// <see cref="WarudoClient.ProtocolVersion"/>; otherwise null. A lower one calls for a newer plugin, a higher one for
    /// a newer client.
    /// </summary>
    public int? PluginProtocol { get; init; }
}
