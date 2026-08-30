using System;

namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// Composes three independently chosen ports into one <see cref="IB3Observability"/>, so a host can, for
/// example, plug in Serilog for logs while leaving metrics and tracing inert.
/// </summary>
public sealed class B3Observability : IB3Observability
{
    /// <summary>Initialises a new composite. Any port left null falls back to the inert implementation.</summary>
    /// <param name="logger">The logging port, or <see langword="null"/> to discard logs.</param>
    /// <param name="metrics">The metrics port, or <see langword="null"/> to discard measurements.</param>
    /// <param name="tracer">The tracing port, or <see langword="null"/> to discard activities.</param>
    public B3Observability(IB3Logger? logger = null, IB3Metrics? metrics = null, IB3Tracer? tracer = null)
    {
        Logger = logger ?? NullObservability.Instance;
        Metrics = metrics ?? NullObservability.Instance;
        Tracer = tracer ?? NullObservability.Instance;
    }

    /// <inheritdoc />
    public IB3Logger Logger { get; }

    /// <inheritdoc />
    public IB3Metrics Metrics { get; }

    /// <inheritdoc />
    public IB3Tracer Tracer { get; }
}
