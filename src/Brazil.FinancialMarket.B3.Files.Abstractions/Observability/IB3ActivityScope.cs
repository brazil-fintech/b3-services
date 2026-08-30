using System;

namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// A unit of traced work. Disposing the scope ends it; if neither <see cref="MarkFailed"/> nor
/// <see cref="MarkSucceeded"/> was called, the outcome is left unset for the tracer to decide.
/// </summary>
public interface IB3ActivityScope : IDisposable
{
    /// <summary>Attaches a dimension to the activity.</summary>
    void SetTag(string key, object? value);

    /// <summary>Marks the activity as completed successfully.</summary>
    void MarkSucceeded();

    /// <summary>Marks the activity as failed and records the cause.</summary>
    void MarkFailed(Exception exception);
}
