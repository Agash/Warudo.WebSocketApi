using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Warudo.Client.DependencyInjection;

/// <summary>Registers the Warudo client.</summary>
public static class WarudoServiceCollectionExtensions
{
    /// <summary>Adds one <see cref="WarudoClient"/> for the whole application. It still has to be connected.</summary>
    /// <param name="services">The services to add it to.</param>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddWarudoClient(
        this IServiceCollection services,
        Action<WarudoClientOptions>? configure = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        OptionsBuilder<WarudoClientOptions> options = services.AddOptions<WarudoClientOptions>();
        if (configure is not null)
        {
            _ = options.Configure(configure);
        }

        services.TryAddSingleton(static provider => new WarudoClient(
            provider.GetRequiredService<IOptions<WarudoClientOptions>>().Value,
            provider.GetService<ILogger<WarudoClient>>()
        ));
        return services;
    }
}
