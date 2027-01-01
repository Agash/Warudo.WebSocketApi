namespace Warudo.Client;

/// <summary>Where the plugin listens, the token to pair with, and how long to wait.</summary>
public sealed class WarudoClientOptions
{
    /// <summary>
    /// Gets or sets the address of the plugin. The port is in the plugin's settings in Warudo, and so is
    /// <b>Allow other computers</b>, which a Warudo on another computer needs.
    /// </summary>
    public Uri Endpoint { get; set; } = new("ws://127.0.0.1:19071/");

    /// <summary>Gets or sets the pairing token, which the plugin's settings in Warudo show.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the names of the events to be sent, which <see cref="WarudoEventNames"/> has. All of them when null.
    /// </summary>
    public IReadOnlyCollection<string>? Events { get; set; }

    /// <summary>Gets or sets how long a call waits for its answer. Opening a scene can take Warudo a while.</summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets or sets the clock the timeouts run on.</summary>
    public TimeProvider TimeProvider { get; set; } = TimeProvider.System;
}
