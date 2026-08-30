using System;
using Brazil.FinancialMarket.B3.Files.Observability;
using Serilog.Events;
using SerilogILogger = Serilog.ILogger;

namespace Brazil.FinancialMarket.B3.Files.Observability.Serilog;

/// <summary>
/// Routes the library's log records into a Serilog pipeline.
/// </summary>
/// <remarks>
/// The adapter passes the message template through untouched rather than formatting it first, so Serilog
/// still sees <c>{RemotePath}</c> and <c>{Dataset}</c> as named properties. That is the whole point of
/// using Serilog: a flattened string would be queryable only by substring.
/// </remarks>
public sealed class SerilogB3Logger : IB3Logger
{
    private readonly SerilogILogger _logger;

    /// <summary>Initialises an adapter over a Serilog logger.</summary>
    /// <param name="logger">The Serilog logger to write to.</param>
    public SerilogB3Logger(SerilogILogger logger) => _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>
    /// Creates an adapter over a Serilog logger contextualised to this library, so records carry a
    /// <c>SourceContext</c> that can be level-filtered independently of the host's own logs.
    /// </summary>
    /// <param name="logger">The Serilog logger, or null to use <c>Serilog.Log.Logger</c>.</param>
    public static SerilogB3Logger ForLibrary(SerilogILogger? logger = null) =>
        new SerilogB3Logger((logger ?? global::Serilog.Log.Logger).ForContext("SourceContext", "Brazil.FinancialMarket.B3.Files"));

    /// <inheritdoc />
    public bool IsEnabled(B3LogLevel level) => _logger.IsEnabled(ToSerilogLevel(level));

    /// <inheritdoc />
    public void Log(B3LogLevel level, Exception? exception, string messageTemplate, params object?[] args) =>
        _logger.Write(ToSerilogLevel(level), exception, messageTemplate, args ?? Array.Empty<object?>());

    /// <summary>Maps a library level onto its Serilog equivalent.</summary>
    /// <remarks>
    /// The two scales line up one-for-one, which is why the library's enum was modelled on them; anything
    /// unrecognised is promoted to <see cref="LogEventLevel.Information"/> rather than dropped.
    /// </remarks>
    public static LogEventLevel ToSerilogLevel(B3LogLevel level) => level switch
    {
        B3LogLevel.Verbose => LogEventLevel.Verbose,
        B3LogLevel.Debug => LogEventLevel.Debug,
        B3LogLevel.Information => LogEventLevel.Information,
        B3LogLevel.Warning => LogEventLevel.Warning,
        B3LogLevel.Error => LogEventLevel.Error,
        B3LogLevel.Fatal => LogEventLevel.Fatal,
        _ => LogEventLevel.Information,
    };

    /// <summary>Maps a Serilog level onto its library equivalent.</summary>
    public static B3LogLevel FromSerilogLevel(LogEventLevel level) => level switch
    {
        LogEventLevel.Verbose => B3LogLevel.Verbose,
        LogEventLevel.Debug => B3LogLevel.Debug,
        LogEventLevel.Information => B3LogLevel.Information,
        LogEventLevel.Warning => B3LogLevel.Warning,
        LogEventLevel.Error => B3LogLevel.Error,
        LogEventLevel.Fatal => B3LogLevel.Fatal,
        _ => B3LogLevel.Information,
    };
}
