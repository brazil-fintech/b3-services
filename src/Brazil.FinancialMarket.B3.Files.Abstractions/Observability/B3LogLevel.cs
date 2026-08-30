namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>Severity of a log record emitted by the library.</summary>
/// <remarks>
/// The values line up with both <c>Microsoft.Extensions.Logging.LogLevel</c> and Serilog's
/// <c>LogEventLevel</c>, so an adapter is a straight mapping rather than a translation table.
/// </remarks>
public enum B3LogLevel
{
    /// <summary>Fine-grained diagnostics, typically off in production.</summary>
    Verbose = 0,

    /// <summary>Internal state useful when diagnosing a problem.</summary>
    Debug = 1,

    /// <summary>The normal flow of the library.</summary>
    Information = 2,

    /// <summary>A recoverable anomaly, such as a retried transfer.</summary>
    Warning = 3,

    /// <summary>An operation failed.</summary>
    Error = 4,

    /// <summary>An unrecoverable failure.</summary>
    Fatal = 5,
}
