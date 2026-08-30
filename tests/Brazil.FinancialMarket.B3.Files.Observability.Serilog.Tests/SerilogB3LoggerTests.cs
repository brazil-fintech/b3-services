using System;
using System.Collections.Generic;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Observability.Serilog;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Brazil.FinancialMarket.B3.Files.Observability.Serilog.Tests;

/// <summary>Captures Serilog events in memory so assertions can inspect the structured properties.</summary>
internal sealed class CapturingSink : ILogEventSink
{
    public List<LogEvent> Events { get; } = new List<LogEvent>();

    public void Emit(LogEvent logEvent) => Events.Add(logEvent);
}

public sealed class SerilogB3LoggerTests
{
    private readonly CapturingSink _sink = new CapturingSink();

    private global::Serilog.ILogger Logger(LogEventLevel minimum = LogEventLevel.Verbose) =>
        new LoggerConfiguration()
            .MinimumLevel.Is(minimum)
            .WriteTo.Sink(_sink)
            .CreateLogger();

    [Fact]
    public void The_message_template_reaches_serilog_unformatted()
    {
        var adapter = new SerilogB3Logger(Logger());

        adapter.Log(B3LogLevel.Information, null, "Downloaded {RemotePath} in {ElapsedMs}ms", "MediaCDI/20260828.txt", 42);

        var evt = Assert.Single(_sink.Events);
        Assert.Equal("Downloaded {RemotePath} in {ElapsedMs}ms", evt.MessageTemplate.Text);
    }

    [Fact]
    public void Named_holes_become_queryable_serilog_properties()
    {
        var adapter = new SerilogB3Logger(Logger());

        adapter.Log(B3LogLevel.Information, null, "Downloaded {RemotePath} in {ElapsedMs}ms", "MediaCDI/20260828.txt", 42);

        var evt = Assert.Single(_sink.Events);
        Assert.Equal("\"MediaCDI/20260828.txt\"", evt.Properties["RemotePath"].ToString());
        Assert.Equal("42", evt.Properties["ElapsedMs"].ToString());
    }

    [Theory]
    [InlineData(B3LogLevel.Verbose, LogEventLevel.Verbose)]
    [InlineData(B3LogLevel.Debug, LogEventLevel.Debug)]
    [InlineData(B3LogLevel.Information, LogEventLevel.Information)]
    [InlineData(B3LogLevel.Warning, LogEventLevel.Warning)]
    [InlineData(B3LogLevel.Error, LogEventLevel.Error)]
    [InlineData(B3LogLevel.Fatal, LogEventLevel.Fatal)]
    public void Levels_map_one_for_one(B3LogLevel source, LogEventLevel expected)
    {
        Assert.Equal(expected, SerilogB3Logger.ToSerilogLevel(source));
        Assert.Equal(source, SerilogB3Logger.FromSerilogLevel(expected));

        new SerilogB3Logger(Logger()).Log(source, null, "x");
        Assert.Equal(expected, Assert.Single(_sink.Events).Level);
    }

    [Fact]
    public void An_unknown_level_falls_back_to_information_rather_than_being_dropped()
    {
        Assert.Equal(LogEventLevel.Information, SerilogB3Logger.ToSerilogLevel((B3LogLevel)99));
        Assert.Equal(B3LogLevel.Information, SerilogB3Logger.FromSerilogLevel((LogEventLevel)99));
    }

    [Fact]
    public void The_exception_is_attached_to_the_event()
    {
        var failure = new InvalidOperationException("boom");

        new SerilogB3Logger(Logger()).Log(B3LogLevel.Error, failure, "Failed");

        Assert.Same(failure, Assert.Single(_sink.Events).Exception);
    }

    [Fact]
    public void IsEnabled_reflects_the_serilog_minimum_level()
    {
        var adapter = new SerilogB3Logger(Logger(LogEventLevel.Warning));

        Assert.False(adapter.IsEnabled(B3LogLevel.Information));
        Assert.True(adapter.IsEnabled(B3LogLevel.Warning));
        Assert.True(adapter.IsEnabled(B3LogLevel.Error));
    }

    [Fact]
    public void A_suppressed_level_writes_nothing()
    {
        new SerilogB3Logger(Logger(LogEventLevel.Error)).Log(B3LogLevel.Debug, null, "quiet");

        Assert.Empty(_sink.Events);
    }

    [Fact]
    public void A_null_argument_array_is_tolerated()
    {
        new SerilogB3Logger(Logger()).Log(B3LogLevel.Information, null, "no holes here", null!);

        Assert.Single(_sink.Events);
    }

    [Fact]
    public void ForLibrary_stamps_a_source_context_that_can_be_filtered_on()
    {
        SerilogB3Logger.ForLibrary(Logger()).Log(B3LogLevel.Information, null, "x");

        Assert.Equal(
            "\"Brazil.FinancialMarket.B3.Files\"",
            Assert.Single(_sink.Events).Properties["SourceContext"].ToString());
    }

    [Fact]
    public void The_extension_helpers_route_through_the_adapter()
    {
        IB3Logger adapter = new SerilogB3Logger(Logger());

        adapter.Information("hello {Name}", "world");
        adapter.Warning("careful");
        adapter.Error(new InvalidOperationException("boom"), "failed");

        Assert.Equal(
            new[] { LogEventLevel.Information, LogEventLevel.Warning, LogEventLevel.Error },
            _sink.Events.Select(e => e.Level));
    }

    [Fact]
    public void Constructor_rejects_a_null_logger()
    {
        Assert.Throws<ArgumentNullException>(() => new SerilogB3Logger(null!));
    }
}
