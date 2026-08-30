using System;
using Brazil.FinancialMarket.B3.Files.Catalog;
using Brazil.FinancialMarket.B3.Files.Client;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Resilience;
using Brazil.FinancialMarket.B3.Files.Time;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Brazil.FinancialMarket.B3.Files.DependencyInjection;

/// <summary>Registers the B3 files client with a dependency-injection container.</summary>
public static class B3FilesServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IB3FilesClient"/> and its default collaborators.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Everything registered here uses <c>TryAdd</c>, so a host that has already registered its own
    /// catalog, retry policy, clock or observability keeps it. The one thing with no default is the
    /// transport: <see cref="IB3FileTransferClientFactory"/> must be supplied, either by one of the
    /// <c>Brazil.FinancialMarket.B3.Files.Transfer.*</c> packages or by your own implementation. Resolving
    /// the client without one throws with a message saying so.
    /// </para>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configureCatalog">
    /// Populates the dataset catalog. When null, the shipped public datasets are registered.
    /// </param>
    /// <returns>A builder for chaining transport and observability configuration.</returns>
    public static B3FilesBuilder AddB3Files(
        this IServiceCollection services,
        Action<B3FileCatalogBuilder>? configureCatalog = null)
    {
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        services.TryAddSingleton<IB3FileCatalog>(_ =>
        {
            var builder = new B3FileCatalogBuilder().AddPublicDatasets();
            configureCatalog?.Invoke(builder);
            return builder.Build();
        });

        services.TryAddSingleton<IB3Observability>(NullObservability.Instance);
        services.TryAddSingleton<IB3Clock>(B3SystemClock.Instance);
        services.TryAddSingleton<IB3RetryPolicy>(_ => new B3ExponentialBackoffRetryPolicy());

        services.TryAddSingleton<IB3FilesClient>(provider => new B3FilesClient(
            RequireTransport(provider),
            provider.GetRequiredService<IB3FileCatalog>(),
            provider.GetRequiredService<IB3Observability>(),
            provider.GetRequiredService<IB3RetryPolicy>(),
            provider.GetRequiredService<IB3Clock>()));

        return new B3FilesBuilder(services);
    }

    /// <summary>Replaces the retry policy.</summary>
    public static B3FilesBuilder UseRetryPolicy(this B3FilesBuilder builder, IB3RetryPolicy retryPolicy)
    {
        if (retryPolicy is null)
        {
            throw new ArgumentNullException(nameof(retryPolicy));
        }

        Guard(builder).Services.AddSingleton(retryPolicy);
        return builder;
    }

    /// <summary>Configures the built-in exponential-backoff retry policy.</summary>
    public static B3FilesBuilder UseRetryPolicy(this B3FilesBuilder builder, Action<B3RetryOptions> configure)
    {
        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        var options = new B3RetryOptions();
        configure(options);
        return builder.UseRetryPolicy(new B3ExponentialBackoffRetryPolicy(options));
    }

    /// <summary>Disables retries, leaving them to an outer layer.</summary>
    public static B3FilesBuilder WithoutRetries(this B3FilesBuilder builder) =>
        builder.UseRetryPolicy(B3NoRetryPolicy.Instance);

    /// <summary>Replaces the observability stack.</summary>
    public static B3FilesBuilder UseObservability(this B3FilesBuilder builder, IB3Observability observability)
    {
        if (observability is null)
        {
            throw new ArgumentNullException(nameof(observability));
        }

        Guard(builder).Services.AddSingleton(observability);
        return builder;
    }

    /// <summary>Composes an observability stack from individually chosen ports.</summary>
    public static B3FilesBuilder UseObservability(
        this B3FilesBuilder builder,
        IB3Logger? logger = null,
        IB3Metrics? metrics = null,
        IB3Tracer? tracer = null) =>
        builder.UseObservability(new B3Observability(logger, metrics, tracer));

    /// <summary>Replaces the clock.</summary>
    public static B3FilesBuilder UseClock(this B3FilesBuilder builder, IB3Clock clock)
    {
        if (clock is null)
        {
            throw new ArgumentNullException(nameof(clock));
        }

        Guard(builder).Services.AddSingleton(clock);
        return builder;
    }

    /// <summary>Supplies the transfer client factory — the transport the client will use.</summary>
    public static B3FilesBuilder UseTransferClientFactory(
        this B3FilesBuilder builder,
        IB3FileTransferClientFactory factory)
    {
        if (factory is null)
        {
            throw new ArgumentNullException(nameof(factory));
        }

        Guard(builder).Services.AddSingleton(factory);
        return builder;
    }

    /// <summary>Supplies the transfer client factory, resolved from the container.</summary>
    public static B3FilesBuilder UseTransferClientFactory(
        this B3FilesBuilder builder,
        Func<IServiceProvider, IB3FileTransferClientFactory> factory)
    {
        if (factory is null)
        {
            throw new ArgumentNullException(nameof(factory));
        }

        Guard(builder).Services.AddSingleton(factory);
        return builder;
    }

    private static B3FilesBuilder Guard(B3FilesBuilder builder) =>
        builder ?? throw new ArgumentNullException(nameof(builder));

    private static IB3FileTransferClientFactory RequireTransport(IServiceProvider provider)
    {
        var factory = provider.GetService<IB3FileTransferClientFactory>();

        if (factory is null)
        {
            throw new InvalidOperationException(
                $"No {nameof(IB3FileTransferClientFactory)} is registered. Call one of the " +
                "Brazil.FinancialMarket.B3.Files transport extensions (for example UseFtp(...) or " +
                "UseSftp(...)), or register your own implementation with UseTransferClientFactory(...).");
        }

        return factory;
    }
}
