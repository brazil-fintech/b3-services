using System;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Observability.Serilog;
using Serilog;
using Serilog.Events;

namespace Brazil.FinancialMarket.B3.Files.Observability.Serilog.Tests;

public sealed class SerilogB3TracerTests
{
    private readonly CapturingSink _sink = new CapturingSink();

    private global::Serilog.ILogger Logger() =>
        new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(_sink).CreateLogger();

    [Fact]
    public void An_activity_writes_nothing_until_it_is_disposed()
    {
        var scope = new SerilogB3Tracer(Logger()).StartActivity("B3.Files.GetDataset");
        scope.SetTag("b3.dataset", "cetip.cdi.average-rate");

        Assert.Empty(_sink.Events);

        scope.Dispose();

        Assert.Single(_sink.Events);
    }

    [Fact]
    public void A_completed_activity_carries_its_tags_and_a_duration()
    {
        using (var scope = new SerilogB3Tracer(Logger()).StartActivity("B3.Files.GetDataset"))
        {
            scope.SetTag("b3.dataset", "cetip.cdi.average-rate");
            scope.MarkSucceeded();
        }

        var evt = Assert.Single(_sink.Events);
        Assert.Equal(LogEventLevel.Debug, evt.Level);
        Assert.Equal("\"cetip.cdi.average-rate\"", evt.Properties["b3.dataset"].ToString());
        Assert.True(evt.Properties.ContainsKey("ElapsedMs"));
        Assert.Equal("\"B3.Files.GetDataset\"", evt.Properties["Activity"].ToString());
    }

    [Fact]
    public void A_failed_activity_is_written_at_error_level_with_its_exception()
    {
        var failure = new InvalidOperationException("boom");

        using (var scope = new SerilogB3Tracer(Logger()).StartActivity("B3.Files.GetDataset"))
        {
            scope.MarkFailed(failure);
        }

        var evt = Assert.Single(_sink.Events);
        Assert.Equal(LogEventLevel.Error, evt.Level);
        Assert.Same(failure, evt.Exception);
    }

    [Fact]
    public void Disposing_twice_writes_a_single_event()
    {
        var scope = new SerilogB3Tracer(Logger()).StartActivity("op");
        scope.Dispose();
        scope.Dispose();

        Assert.Single(_sink.Events);
    }

    [Fact]
    public void The_activity_level_is_configurable()
    {
        using (new SerilogB3Tracer(Logger(), LogEventLevel.Information).StartActivity("op"))
        {
        }

        Assert.Equal(LogEventLevel.Information, Assert.Single(_sink.Events).Level);
    }

    [Fact]
    public void A_blank_tag_key_is_ignored_rather_than_throwing()
    {
        using (var scope = new SerilogB3Tracer(Logger()).StartActivity("op"))
        {
            scope.SetTag(string.Empty, "value");
        }

        Assert.Single(_sink.Events);
    }

    [Fact]
    public void Constructor_rejects_a_null_logger()
    {
        Assert.Throws<ArgumentNullException>(() => new SerilogB3Tracer(null!));
    }
}
