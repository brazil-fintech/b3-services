using System;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Observability.Serilog;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace Brazil.FinancialMarket.B3.Files.Observability.Serilog.Tests;

public sealed class SerilogB3FilesBuilderExtensionsTests
{
    private readonly CapturingSink _sink = new CapturingSink();

    private global::Serilog.ILogger Logger() =>
        new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(_sink).CreateLogger();

    private IB3Observability Resolve(bool includeActivityTracing = false) =>
        new ServiceCollection()
            .AddB3Files()
            .UseSerilog(Logger(), includeActivityTracing)
            .Services
            .BuildServiceProvider()
            .GetRequiredService<IB3Observability>();

    [Fact]
    public void UseSerilog_registers_the_logger_adapter()
    {
        Assert.IsType<SerilogB3Logger>(Resolve().Logger);
    }

    [Fact]
    public void Tracing_is_off_by_default_so_it_does_not_duplicate_a_real_tracing_backend()
    {
        Assert.Same(NullObservability.Instance, Resolve().Tracer);
    }

    [Fact]
    public void Tracing_can_be_opted_into()
    {
        Assert.IsType<SerilogB3Tracer>(Resolve(includeActivityTracing: true).Tracer);
    }

    [Fact]
    public void Metrics_stay_inert_unless_a_port_is_supplied()
    {
        Assert.Same(NullObservability.Instance, Resolve().Metrics);
    }

    [Fact]
    public void Logs_written_through_the_registered_adapter_reach_the_sink()
    {
        Resolve().Logger.Information("hello {Name}", "world");

        Assert.Single(_sink.Events);
    }

    [Fact]
    public void UseSerilog_rejects_a_null_builder()
    {
        Assert.Throws<ArgumentNullException>(() => ((B3FilesBuilder)null!).UseSerilog(Logger()));
    }
}
