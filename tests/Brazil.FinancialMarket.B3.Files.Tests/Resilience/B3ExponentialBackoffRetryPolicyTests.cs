using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Resilience;

namespace Brazil.FinancialMarket.B3.Files.Tests.Resilience;

public sealed class B3ExponentialBackoffRetryPolicyTests
{
    private readonly List<TimeSpan> _delays = new List<TimeSpan>();

    private B3ExponentialBackoffRetryPolicy Policy(B3RetryOptions? options = null) =>
        new B3ExponentialBackoffRetryPolicy(
            options ?? new B3RetryOptions { JitterRatio = 0 },
            delay: (duration, _) =>
            {
                _delays.Add(duration);
                return Task.CompletedTask;
            });

    [Fact]
    public async Task A_successful_operation_runs_once_and_never_sleeps()
    {
        var attempts = 0;

        var result = await Policy().ExecuteAsync("op", (attempt, _) =>
        {
            attempts++;
            return Task.FromResult(attempt);
        });

        Assert.Equal(1, result);
        Assert.Equal(1, attempts);
        Assert.Empty(_delays);
    }

    [Fact]
    public async Task A_transient_failure_is_retried_until_it_succeeds()
    {
        var attempts = 0;

        var result = await Policy().ExecuteAsync<string>("op", (attempt, _) =>
        {
            attempts++;
            if (attempt < 3)
            {
                throw new B3TransferException("temporarily unavailable");
            }

            return Task.FromResult("ok");
        });

        Assert.Equal("ok", result);
        Assert.Equal(3, attempts);
        Assert.Equal(2, _delays.Count);
    }

    [Fact]
    public async Task Delays_grow_exponentially_and_are_capped()
    {
        var options = new B3RetryOptions
        {
            MaxAttempts = 5,
            BaseDelay = TimeSpan.FromMilliseconds(100),
            BackoffFactor = 2,
            MaxDelay = TimeSpan.FromMilliseconds(300),
            JitterRatio = 0,
        };

        await Assert.ThrowsAsync<B3TransferException>(
            () => Policy(options).ExecuteAsync<int>("op", (_, _) => throw new B3TransferException("nope")));

        Assert.Equal(
            new[] { 100d, 200d, 300d, 300d },
            _delays.ConvertAll(d => d.TotalMilliseconds));
    }

    [Fact]
    public async Task Jitter_keeps_the_delay_within_the_configured_band()
    {
        var options = new B3RetryOptions
        {
            MaxAttempts = 20,
            BaseDelay = TimeSpan.FromMilliseconds(100),
            BackoffFactor = 1,
            MaxDelay = TimeSpan.FromMilliseconds(100),
            JitterRatio = 0.25,
        };

        await Assert.ThrowsAsync<B3TransferException>(
            () => Policy(options).ExecuteAsync<int>("op", (_, _) => throw new B3TransferException("nope")));

        Assert.All(_delays, delay =>
        {
            Assert.InRange(delay.TotalMilliseconds, 75, 125);
        });
        Assert.True(_delays.Count > 1);
    }

    [Fact]
    public async Task The_last_failure_is_rethrown_after_the_attempt_budget_is_spent()
    {
        var attempts = 0;

        var ex = await Assert.ThrowsAsync<B3TransferException>(() =>
            Policy(new B3RetryOptions { MaxAttempts = 3, JitterRatio = 0 })
                .ExecuteAsync<int>("op", (attempt, _) =>
                {
                    attempts++;
                    throw new B3TransferException($"failure {attempt}");
                }));

        Assert.Equal(3, attempts);
        Assert.Equal("failure 3", ex.Message);
    }

    [Fact]
    public async Task A_missing_file_is_not_transient_and_fails_immediately()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<B3FileNotFoundException>(() =>
            Policy().ExecuteAsync<int>("op", (_, _) =>
            {
                attempts++;
                throw B3FileNotFoundException.ForPath("Public/missing.txt");
            }));

        Assert.Equal(1, attempts);
        Assert.Empty(_delays);
    }

    [Fact]
    public async Task A_parse_failure_is_not_transient()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<B3ParseException>(() =>
            Policy().ExecuteAsync<int>("op", (_, _) =>
            {
                attempts++;
                throw new B3ParseException("bad layout");
            }));

        Assert.Equal(1, attempts);
    }

    [Theory]
    [MemberData(nameof(TransientFailures))]
    public async Task Network_level_failures_are_treated_as_transient(Exception failure)
    {
        var attempts = 0;

        await Assert.ThrowsAnyAsync<Exception>(() =>
            Policy(new B3RetryOptions { MaxAttempts = 2, JitterRatio = 0 })
                .ExecuteAsync<int>("op", (_, _) =>
                {
                    attempts++;
                    throw failure;
                }));

        Assert.Equal(2, attempts);
    }

    public static TheoryData<Exception> TransientFailures() => new TheoryData<Exception>
    {
        new IOException("connection reset"),
        new TimeoutException("timed out"),
        new SocketException(10054),
        new B3TransferException("530 busy"),
    };

    [Fact]
    public async Task An_already_cancelled_token_short_circuits_before_the_operation_runs()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var attempts = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Policy().ExecuteAsync<int>("op", (_, _) =>
            {
                attempts++;
                return Task.FromResult(0);
            }, cts.Token));

        Assert.Equal(0, attempts);
    }

    [Fact]
    public async Task Cancellation_raised_inside_the_operation_is_not_retried()
    {
        using var cts = new CancellationTokenSource();
        var attempts = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Policy().ExecuteAsync<int>("op", (_, token) =>
            {
                attempts++;
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult(0);
            }, cts.Token));

        Assert.Equal(1, attempts);
        Assert.Empty(_delays);
    }

    [Fact]
    public async Task A_transient_failure_after_cancellation_is_not_retried()
    {
        using var cts = new CancellationTokenSource();
        var attempts = 0;

        await Assert.ThrowsAsync<B3TransferException>(() =>
            Policy().ExecuteAsync<int>("op", (_, _) =>
            {
                attempts++;
                cts.Cancel();
                throw new B3TransferException("transient, but we are shutting down");
            }, cts.Token));

        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task A_custom_transience_predicate_overrides_the_default()
    {
        var options = new B3RetryOptions
        {
            MaxAttempts = 3,
            JitterRatio = 0,
            IsTransient = static ex => ex is InvalidOperationException,
        };
        var attempts = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Policy(options).ExecuteAsync<int>("op", (_, _) =>
            {
                attempts++;
                throw new InvalidOperationException("retry me");
            }));

        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task The_no_retry_policy_runs_the_operation_exactly_once()
    {
        var attempts = 0;

        await Assert.ThrowsAsync<B3TransferException>(() =>
            B3NoRetryPolicy.Instance.ExecuteAsync<int>("op", (_, _) =>
            {
                attempts++;
                throw new B3TransferException("nope");
            }));

        Assert.Equal(1, attempts);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Options_reject_a_non_positive_attempt_budget(int attempts)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new B3RetryOptions { MaxAttempts = attempts });
    }

    [Fact]
    public void Options_reject_an_out_of_band_jitter_ratio()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new B3RetryOptions { JitterRatio = -0.1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new B3RetryOptions { JitterRatio = 1.1 });
    }

    [Fact]
    public void Options_reject_a_backoff_factor_below_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new B3RetryOptions { BackoffFactor = 0.9 });
    }

    [Fact]
    public async Task Execute_rejects_a_null_operation()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => Policy().ExecuteAsync<int>("op", null!));
    }
}
