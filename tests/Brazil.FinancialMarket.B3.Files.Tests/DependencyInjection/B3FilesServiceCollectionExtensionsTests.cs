using System;
using System.Linq;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Catalog;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Resilience;
using Brazil.FinancialMarket.B3.Files.Tests.Fakes;
using Brazil.FinancialMarket.B3.Files.Time;
using Microsoft.Extensions.DependencyInjection;

namespace Brazil.FinancialMarket.B3.Files.Tests.DependencyInjection;

public sealed class B3FilesServiceCollectionExtensionsTests
{
    private readonly FakeRemoteServer _server = new FakeRemoteServer();

    private ServiceCollection Services()
    {
        var services = new ServiceCollection();
        return services;
    }

    [Fact]
    public void Resolving_the_client_without_a_transport_explains_what_is_missing()
    {
        var provider = Services().AddB3Files().Services.BuildServiceProvider();

        var ex = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IB3FilesClient>());
        Assert.Contains("IB3FileTransferClientFactory", ex.Message, StringComparison.Ordinal);
        Assert.Contains("UseTransferClientFactory", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_fully_wired_container_produces_a_working_client()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");

        var provider = Services()
            .AddB3Files()
            .UseTransferClientFactory(_server.Factory)
            .Services
            .BuildServiceProvider();

        var result = await provider
            .GetRequiredService<IB3FilesClient>()
            .GetAsync(B3PublicDatasets.CdiAverageRate, new TradeDate(2026, 8, 28));

        Assert.Equal(13.90000m, result.Single().AnnualRatePercent);
    }

    [Fact]
    public void The_public_datasets_are_registered_by_default()
    {
        var provider = Services().AddB3Files().Services.BuildServiceProvider();
        var catalog = provider.GetRequiredService<IB3FileCatalog>();

        Assert.True(catalog.Contains(B3PublicDatasets.CdiAverageRate));
        Assert.True(catalog.Contains(B3PublicDatasets.DiIndex));
    }

    [Fact]
    public void Extra_datasets_can_be_added_alongside_the_shipped_ones()
    {
        var custom = new B3Dataset<B3DelimitedRecord>("acme.custom");

        var provider = Services()
            .AddB3Files(catalog => catalog.Add(custom, "Acme/{yyyyMMdd}.csv", B3Parsers.Delimited()))
            .Services
            .BuildServiceProvider();

        var catalog = provider.GetRequiredService<IB3FileCatalog>();
        Assert.True(catalog.Contains(custom));
        Assert.True(catalog.Contains(B3PublicDatasets.CdiAverageRate));
    }

    [Fact]
    public void A_shipped_dataset_can_be_repointed_at_a_mirror()
    {
        var provider = Services()
            .AddB3Files(catalog => catalog.Replace(
                B3PublicDatasets.CdiAverageRate,
                "mirror/cdi/{yyyyMMdd}.txt",
                B3Parsers.SingleValue((text, context) =>
                    new global::Brazil.FinancialMarket.B3.Files.Domain.MarketData.CdiAverageRate(context.Date, B3NumberFormat.ParseDecimal(text)))))
            .Services
            .BuildServiceProvider();

        var registration = provider.GetRequiredService<IB3FileCatalog>().Get(B3PublicDatasets.CdiAverageRate);

        Assert.Equal("mirror/cdi/20260828.txt", registration.ResolvePath(new TradeDate(2026, 8, 28)));
    }

    [Fact]
    public void Defaults_are_applied_for_every_optional_collaborator()
    {
        var provider = Services().AddB3Files().Services.BuildServiceProvider();

        Assert.Same(NullObservability.Instance, provider.GetRequiredService<IB3Observability>());
        Assert.IsType<B3ExponentialBackoffRetryPolicy>(provider.GetRequiredService<IB3RetryPolicy>());
        Assert.IsType<B3SystemClock>(provider.GetRequiredService<IB3Clock>());
    }

    [Fact]
    public void An_observability_stack_chosen_by_the_host_wins()
    {
        var recording = new RecordingObservability();

        var provider = Services()
            .AddB3Files()
            .UseObservability(recording)
            .Services
            .BuildServiceProvider();

        Assert.Same(recording, provider.GetRequiredService<IB3Observability>());
    }

    [Fact]
    public void Observability_ports_can_be_chosen_individually()
    {
        var recording = new RecordingObservability();

        var provider = Services()
            .AddB3Files()
            .UseObservability(logger: recording)
            .Services
            .BuildServiceProvider();

        var observability = provider.GetRequiredService<IB3Observability>();
        Assert.Same(recording, observability.Logger);
        Assert.Same(NullObservability.Instance, observability.Metrics);
        Assert.Same(NullObservability.Instance, observability.Tracer);
    }

    [Fact]
    public void Retries_can_be_tuned_or_switched_off()
    {
        var tuned = Services().AddB3Files().UseRetryPolicy(o => o.MaxAttempts = 7).Services.BuildServiceProvider();
        var none = Services().AddB3Files().WithoutRetries().Services.BuildServiceProvider();

        Assert.IsType<B3ExponentialBackoffRetryPolicy>(tuned.GetRequiredService<IB3RetryPolicy>());
        Assert.Same(B3NoRetryPolicy.Instance, none.GetRequiredService<IB3RetryPolicy>());
    }

    [Fact]
    public void A_clock_chosen_by_the_host_wins()
    {
        var clock = new B3FixedClock(DateTimeOffset.UnixEpoch);

        var provider = Services().AddB3Files().UseClock(clock).Services.BuildServiceProvider();

        Assert.Same(clock, provider.GetRequiredService<IB3Clock>());
    }

    [Fact]
    public void A_host_registration_made_before_AddB3Files_is_not_overwritten()
    {
        var recording = new RecordingObservability();
        var services = Services();
        services.AddSingleton<IB3Observability>(recording);

        services.AddB3Files();

        Assert.Same(recording, services.BuildServiceProvider().GetRequiredService<IB3Observability>());
    }

    [Fact]
    public void The_client_is_registered_as_a_singleton()
    {
        var provider = Services()
            .AddB3Files()
            .UseTransferClientFactory(_server.Factory)
            .Services
            .BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<IB3FilesClient>(), provider.GetRequiredService<IB3FilesClient>());
    }

    [Fact]
    public void Calling_AddB3Files_twice_does_not_duplicate_registrations()
    {
        var services = Services();
        services.AddB3Files();
        services.AddB3Files();

        Assert.Single(services, d => d.ServiceType == typeof(IB3FilesClient));
    }

    [Fact]
    public void Extension_methods_reject_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => ((ServiceCollection)null!).AddB3Files());
        Assert.Throws<ArgumentNullException>(() => Services().AddB3Files().UseObservability((IB3Observability)null!));
        Assert.Throws<ArgumentNullException>(() => Services().AddB3Files().UseClock(null!));
        Assert.Throws<ArgumentNullException>(() => Services().AddB3Files().UseRetryPolicy((IB3RetryPolicy)null!));
        Assert.Throws<ArgumentNullException>(
            () => Services().AddB3Files().UseTransferClientFactory((global::Brazil.FinancialMarket.B3.Files.Transfer.IB3FileTransferClientFactory)null!));
    }
}
