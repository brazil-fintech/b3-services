using System;
using System.Threading;
using System.Threading.Tasks;

namespace Brazil.FinancialMarket.B3.Files.Resilience;

/// <summary>
/// Decides how transient transfer failures are retried.
/// </summary>
/// <remarks>
/// This is a port so that hosts already standardised on Polly, or on a platform-specific resilience
/// pipeline, can plug it in instead of running two competing retry stacks. The library ships a small
/// exponential-backoff default so that the common case needs no extra dependency.
/// </remarks>
public interface IB3RetryPolicy
{
    /// <summary>Runs an operation, retrying it while the policy judges the failure transient.</summary>
    /// <typeparam name="TResult">The operation's result type.</typeparam>
    /// <param name="operationName">A short name used in logs and metrics, for example <c>OpenRead</c>.</param>
    /// <param name="operation">
    /// The work to run. It receives the 1-based attempt number, and must be safe to invoke more than once.
    /// </param>
    /// <param name="cancellationToken">Cancels the operation and any pending backoff.</param>
    /// <returns>The result of the first successful attempt.</returns>
    Task<TResult> ExecuteAsync<TResult>(
        string operationName,
        Func<int, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default);
}
