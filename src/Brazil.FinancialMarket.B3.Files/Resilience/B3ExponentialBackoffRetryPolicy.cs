using System;
using System.Threading;
using System.Threading.Tasks;

namespace Brazil.FinancialMarket.B3.Files.Resilience;

/// <summary>
/// The default retry policy: exponential backoff with jitter, bounded by an attempt budget.
/// </summary>
/// <remarks>
/// Shipping a policy rather than taking a dependency on a resilience framework keeps the core package free
/// of one; a host that already runs Polly implements <see cref="IB3RetryPolicy"/> over its own pipeline and
/// registers that instead.
/// </remarks>
public sealed class B3ExponentialBackoffRetryPolicy : IB3RetryPolicy
{
    private readonly B3RetryOptions _options;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Func<double> _random;

    /// <summary>Initialises a policy with the default options.</summary>
    public B3ExponentialBackoffRetryPolicy()
        : this(new B3RetryOptions())
    {
    }

    /// <summary>Initialises a policy.</summary>
    /// <param name="options">The backoff configuration.</param>
    /// <param name="delay">
    /// How to wait between attempts. Defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>;
    /// tests substitute it to keep the suite instant.
    /// </param>
    /// <param name="random">
    /// A source of values in <c>[0,1)</c> for jitter. Defaults to a thread-safe shared generator.
    /// </param>
    public B3ExponentialBackoffRetryPolicy(
        B3RetryOptions options,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        Func<double>? random = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _delay = delay ?? ((duration, token) => Task.Delay(duration, token));
        _random = random ?? DefaultRandom;
    }

    /// <inheritdoc />
    public async Task<TResult> ExecuteAsync<TResult>(
        string operationName,
        Func<int, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        if (operation is null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        var isTransient = _options.TransienceRule;

        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                return await operation(attempt, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (
                attempt < _options.MaxAttempts &&
                !cancellationToken.IsCancellationRequested &&
                ex is not OperationCanceledException &&
                isTransient(ex))
            {
                await _delay(ComputeDelay(attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private TimeSpan ComputeDelay(int attempt)
    {
        // attempt is 1-based, so the first backoff is exactly BaseDelay.
        var scaled = _options.BaseDelay.TotalMilliseconds * Math.Pow(_options.BackoffFactor, attempt - 1);
        var capped = Math.Min(scaled, _options.MaxDelay.TotalMilliseconds);

        if (_options.JitterRatio > 0d && capped > 0d)
        {
            // Spread symmetrically around the nominal delay: [1 - r, 1 + r].
            var factor = 1d + (((_random() * 2d) - 1d) * _options.JitterRatio);
            capped *= factor;
        }

        return TimeSpan.FromMilliseconds(Math.Max(0d, capped));
    }

    private static double DefaultRandom() =>
#if NET6_0_OR_GREATER
        Random.Shared.NextDouble();
#else
        ThreadLocalRandom.Value!.NextDouble();
#endif

#if !NET6_0_OR_GREATER
    private static readonly ThreadLocal<Random> ThreadLocalRandom =
        new ThreadLocal<Random>(() => new Random(Guid.NewGuid().GetHashCode()));
#endif
}
