using System.Globalization;

namespace Warudo.WebSocketApi;

/// <summary>
/// Decides who may pair. An address that gave several wrong tokens has to wait before it is listened to again, whatever it
/// gives then.
/// </summary>
/// <remarks>Everything runs on Warudo's main thread.</remarks>
/// <param name="token">The pairing token.</param>
/// <param name="clock">Tells the time since some fixed moment.</param>
public sealed class PairingGuard(string token, Func<TimeSpan> clock)
{
    /// <summary>How many wrong tokens an address may give before it has to wait.</summary>
    public const int AllowedMistakes = 5;

    private readonly Dictionary<string, (int Mistakes, TimeSpan Until)> _mistaken =
    [
        with(StringComparer.Ordinal),
    ];

    /// <summary>Gets how long an address waits. Its mistakes are forgotten that long after the last one.</summary>
    public static TimeSpan Wait { get; } = TimeSpan.FromMinutes(1);

    /// <summary>Lets a client pair, or refuses it.</summary>
    /// <param name="address">Where the client is.</param>
    /// <param name="given">The token it gave.</param>
    /// <exception cref="RpcException">The token is wrong, or the address has to wait.</exception>
    public void Check(string address, string given)
    {
        if (given is null)
        {
            throw new ArgumentNullException(nameof(given));
        }

        TimeSpan now = clock();
        foreach (
            string past in _mistaken.Where(m => m.Value.Until <= now).Select(m => m.Key).ToList()
        )
        {
            _ = _mistaken.Remove(past);
        }

        (int mistakes, TimeSpan until) = _mistaken.GetValueOrDefault(address);
        if (mistakes >= AllowedMistakes)
        {
            // Attempts while it waits do not make the wait longer.
            string seconds = Math.Ceiling((until - now).TotalSeconds)
                .ToString(CultureInfo.InvariantCulture);
            throw new RpcException(
                RpcErrorCode.TooManyAttempts,
                $"Too many wrong pairing tokens. Try again in {seconds} seconds."
            );
        }

        if (!AreSame(token, given))
        {
            _mistaken[address] = (mistakes + 1, now + Wait);
            throw new RpcException(
                RpcErrorCode.Unauthorized,
                "The pairing token is wrong. The plugin's settings in Warudo show it."
            );
        }

        _ = _mistaken.Remove(address);
    }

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
}
