using System.Diagnostics.CodeAnalysis;
using Object = UnityEngine.Object;

namespace Warudo.WebSocketApi;

/// <summary>Tells whether an object of Unity is still there.</summary>
internal static class UnityObjects
{
    /// <summary>Whether there is no object, or Unity has destroyed it.</summary>
    /// <param name="value">The object.</param>
    /// <returns>Whether it is gone.</returns>
    [SuppressMessage(
        "Style",
        "RCS1248",
        Justification = "A destroyed object equals null by Unity's own operator only, which a pattern does not call."
    )]
    public static bool IsGone([NotNullWhen(false)] this Object? value) => value == null;
}
