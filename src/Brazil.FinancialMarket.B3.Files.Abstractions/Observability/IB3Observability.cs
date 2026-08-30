namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// The single observability seam the library depends on: logs, metrics and traces.
/// </summary>
/// <remarks>
/// Grouping the three ports behind one interface keeps constructor signatures stable as the library grows,
/// while each port stays individually substitutable — a host can wire a real logger and leave metrics and
/// tracing inert.
/// </remarks>
public interface IB3Observability
{
    /// <summary>The logging port.</summary>
    IB3Logger Logger { get; }

    /// <summary>The metrics port.</summary>
    IB3Metrics Metrics { get; }

    /// <summary>The tracing port.</summary>
    IB3Tracer Tracer { get; }
}
