using System;
using System.Collections.Generic;

namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// An observability implementation that discards everything. It is the default so that a consumer who has
/// not chosen a stack still gets a working client, and it lets tests run without a logging fixture.
/// </summary>
public sealed class NullObservability : IB3Observability, IB3Logger, IB3Metrics, IB3Tracer, IB3ActivityScope
{
    private NullObservability()
    {
    }

    /// <summary>The shared instance.</summary>
    public static NullObservability Instance { get; } = new NullObservability();

    /// <inheritdoc />
    public IB3Logger Logger => this;

    /// <inheritdoc />
    public IB3Metrics Metrics => this;

    /// <inheritdoc />
    public IB3Tracer Tracer => this;

    /// <inheritdoc />
    public bool IsEnabled(B3LogLevel level) => false;

    /// <inheritdoc />
    public void Log(B3LogLevel level, Exception? exception, string messageTemplate, params object?[] args)
    {
    }

    /// <inheritdoc />
    public void Count(string name, long delta = 1, IReadOnlyList<KeyValuePair<string, object?>>? tags = null)
    {
    }

    /// <inheritdoc />
    public void Record(string name, double value, IReadOnlyList<KeyValuePair<string, object?>>? tags = null)
    {
    }

    /// <inheritdoc />
    public IB3ActivityScope StartActivity(string name) => this;

    /// <inheritdoc />
    public void SetTag(string key, object? value)
    {
    }

    /// <inheritdoc />
    public void MarkSucceeded()
    {
    }

    /// <inheritdoc />
    public void MarkFailed(Exception exception)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
