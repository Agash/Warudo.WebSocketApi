using Warudo.Core;
using WarudoSeverity = Warudo.Core.Server.ToastSeverity;

namespace Warudo.WebSocketApi.Api;

/// <inheritdoc/>
internal sealed class UiApi : IUiApi
{
    public Task ToastAsync(string header, string message, ToastSeverity? severity, double? seconds)
    {
        Context.Service.Toast(
            severity switch
            {
                ToastSeverity.Success => WarudoSeverity.Success,
                ToastSeverity.Warning => WarudoSeverity.Warning,
                ToastSeverity.Error => WarudoSeverity.Error,
                _ => WarudoSeverity.Info,
            },
            header,
            summary: message,
            message: null,
            TimeSpan.FromSeconds(seconds ?? 5)
        );
        return Task.CompletedTask;
    }
}
