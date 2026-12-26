using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Veadotube.Client.DependencyInjection;

/// <summary>Registers the veadotube client.</summary>
public static class VeadotubeServiceCollectionExtensions
{
    /// <summary>Adds one <see cref="VeadotubeClient"/> for the whole application. It still has to be connected.</summary>
    /// <param name="services">The services to add it to.</param>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddVeadotubeClient(
        this IServiceCollection services,
        Action<VeadotubeClientOptions>? configure = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        OptionsBuilder<VeadotubeClientOptions> options =
            services.AddOptions<VeadotubeClientOptions>();
        if (configure is not null)
        {
            _ = options.Configure(configure);
        }

        services.TryAddSingleton(static provider => new VeadotubeClient(
            provider.GetRequiredService<IOptions<VeadotubeClientOptions>>().Value,
            provider.GetService<ILogger<VeadotubeClient>>()
        ));
        return services;
    }
}
