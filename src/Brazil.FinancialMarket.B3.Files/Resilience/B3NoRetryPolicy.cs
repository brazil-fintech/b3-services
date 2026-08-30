using System;
using System.Threading;
using System.Threading.Tasks;

namespace Brazil.FinancialMarket.B3.Files.Resilience;

/// <summary>
/// A policy that runs the operation once and lets any failure through.
/// </summary>
/// <remarks>
/// Register this when retries belong to an outer layer — a message-queue redelivery, a job scheduler, or a
/// service-mesh policy — so the same failure is not retried at two levels and multiplied.
/// </remarks>
public sealed class B3NoRetryPolicy : IB3RetryPolicy
{
    private B3NoRetryPolicy()
    {
    }

    /// <summary>The shared instance.</summary>
    public static B3NoRetryPolicy Instance { get; } = new B3NoRetryPolicy();

    /// <inheritdoc />
    public Task<TResult> ExecuteAsync<TResult>(
        string operationName,
        Func<int, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        if (operation is null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return operation(1, cancellationToken);
    }
}
