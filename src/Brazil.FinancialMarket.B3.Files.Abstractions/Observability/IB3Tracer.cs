namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// The distributed-tracing port. Implement it to bridge library operations onto OpenTelemetry,
/// <c>System.Diagnostics.ActivitySource</c>, or any other tracing stack.
/// </summary>
public interface IB3Tracer
{
    /// <summary>Starts a new activity.</summary>
    /// <param name="name">The operation name, for example <c>B3.Files.GetDataset</c>.</param>
    /// <returns>
    /// A scope that must be disposed when the operation ends. Implementations that are not currently
    /// sampling should return an inert scope rather than <see langword="null"/>.
    /// </returns>
    IB3ActivityScope StartActivity(string name);
}
