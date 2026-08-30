using System;
using System.IO;
using System.Net.Sockets;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Resilience;

/// <summary>How <see cref="B3ExponentialBackoffRetryPolicy"/> retries a failed transfer.</summary>
public sealed class B3RetryOptions
{
    private int _maxAttempts = 3;
    private TimeSpan _baseDelay = TimeSpan.FromMilliseconds(500);
    private TimeSpan _maxDelay = TimeSpan.FromSeconds(30);
    private double _backoffFactor = 2d;
    private double _jitterRatio = 0.2d;

    /// <summary>Total attempts, including the first. Defaults to 3.</summary>
    public int MaxAttempts
    {
        get => _maxAttempts;
        set => _maxAttempts = value >= 1
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "At least one attempt is required.");
    }

    /// <summary>The delay before the second attempt. Defaults to 500&#160;ms.</summary>
    public TimeSpan BaseDelay
    {
        get => _baseDelay;
        set => _baseDelay = value >= TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must not be negative.");
    }

    /// <summary>The ceiling on any single delay. Defaults to 30&#160;seconds.</summary>
    public TimeSpan MaxDelay
    {
        get => _maxDelay;
        set => _maxDelay = value >= TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must not be negative.");
    }

    /// <summary>The multiplier applied to the delay after each failure. Defaults to 2.</summary>
    public double BackoffFactor
    {
        get => _backoffFactor;
        set => _backoffFactor = value >= 1d
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must be at least 1.");
    }

    /// <summary>
    /// How much each delay is randomised, as a fraction of itself. <c>0.2</c> (the default) spreads a delay
    /// over ±20%.
    /// </summary>
    /// <remarks>
    /// Jitter matters here because the whole market pulls the same file within minutes of publication;
    /// without it, every failed client retries in lockstep and re-creates the load that caused the failure.
    /// </remarks>
    public double JitterRatio
    {
        get => _jitterRatio;
        set => _jitterRatio = value is >= 0d and <= 1d
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must be between 0 and 1.");
    }

    /// <summary>
    /// Decides whether a failure is worth retrying. Null (the default) uses
    /// <see cref="IsTransientByDefault"/>.
    /// </summary>
    public Func<Exception, bool>? IsTransient { get; set; }

    /// <summary>
    /// The default transience rule: network-level failures and generic transfer errors are retried; a
    /// missing file, a bad layout and a configuration error are not.
    /// </summary>
    /// <remarks>
    /// <see cref="B3FileNotFoundException"/> is excluded on purpose. B3 publish each file some minutes
    /// after the close, so an absent file means "not yet", and hammering the server for the next few
    /// hundred milliseconds cannot change that. That retry belongs in the caller's schedule.
    /// </remarks>
    public static bool IsTransientByDefault(Exception exception) => exception switch
    {
        null => false,
        B3FileNotFoundException => false,
        B3ParseException => false,
        B3DatasetNotRegisteredException => false,
        B3TransferException => true,
        SocketException => true,
        IOException => true,
        TimeoutException => true,
        OperationCanceledException => false,
        _ => false,
    };

    internal Func<Exception, bool> TransienceRule => IsTransient ?? IsTransientByDefault;
}
