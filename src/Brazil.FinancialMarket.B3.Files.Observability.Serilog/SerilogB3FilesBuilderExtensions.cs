using System;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Observability;
using Serilog.Events;
using SerilogILogger = Serilog.ILogger;

namespace Brazil.FinancialMarket.B3.Files.Observability.Serilog;

/// <summary>Wires Serilog into the B3 files client.</summary>
public static class SerilogB3FilesBuilderExtensions
{
    /// <summary>
    /// Routes the library's logs into Serilog.
    /// </summary>
    /// <param name="builder">The builder returned by <c>AddB3Files</c>.</param>
    /// <param name="logger">
    /// The Serilog logger, or null to use the static <c>Serilog.Log.Logger</c> resolved at registration time.
    /// </param>
    /// <param name="includeActivityTracing">
    /// Also record each operation's duration and tags as Serilog events. Leave this off when the host has a
    /// real tracing backend, so the two do not both report the same spans.
    /// </param>
    /// <param name="activityLevel">The level activity events are written at, when they are enabled.</param>
    /// <param name="metrics">An optional metrics port; metrics are discarded when null.</param>
    public static B3FilesBuilder UseSerilog(
        this B3FilesBuilder builder,
        SerilogILogger? logger = null,
        bool includeActivityTracing = false,
        LogEventLevel activityLevel = LogEventLevel.Debug,
        IB3Metrics? metrics = null)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        var target = (logger ?? global::Serilog.Log.Logger)
            .ForContext("SourceContext", "Brazil.FinancialMarket.B3.Files");

        return builder.UseObservability(
            logger: new SerilogB3Logger(target),
            metrics: metrics,
            tracer: includeActivityTracing ? new SerilogB3Tracer(target, activityLevel) : null);
    }
}
