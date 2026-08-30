using System;

namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// The logging port. Implement it to route library logs into whatever logging stack the host uses.
/// </summary>
/// <remarks>
/// The signature is deliberately message-template based rather than pre-formatted, so structured sinks
/// keep the properties (<c>{RemotePath}</c>, <c>{Dataset}</c>) as queryable fields instead of receiving
/// an already-flattened string.
/// </remarks>
public interface IB3Logger
{
    /// <summary>Whether records at <paramref name="level"/> would be recorded.</summary>
    /// <remarks>
    /// Callers check this before building expensive arguments; implementations should make it cheap.
    /// </remarks>
    bool IsEnabled(B3LogLevel level);

    /// <summary>Writes a log record.</summary>
    /// <param name="level">The severity.</param>
    /// <param name="exception">The associated exception, when there is one.</param>
    /// <param name="messageTemplate">A message template with named holes, for example <c>"Downloaded {RemotePath}"</c>.</param>
    /// <param name="args">The values for the holes in <paramref name="messageTemplate"/>, in order.</param>
    void Log(B3LogLevel level, Exception? exception, string messageTemplate, params object?[] args);
}
