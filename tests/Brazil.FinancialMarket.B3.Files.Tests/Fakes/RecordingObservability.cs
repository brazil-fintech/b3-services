using System;
using System.Collections.Generic;
using Brazil.FinancialMarket.B3.Files.Observability;

namespace Brazil.FinancialMarket.B3.Files.Tests.Fakes;

internal sealed record LogRecord(B3LogLevel Level, string MessageTemplate, Exception? Exception, object?[] Args);

internal sealed record MetricRecord(string Name, double Value, bool IsCounter);

internal sealed class RecordingObservability : IB3Observability, IB3Logger, IB3Metrics, IB3Tracer
{
    public List<LogRecord> Logs { get; } = new List<LogRecord>();

    public List<MetricRecord> Metrics { get; } = new List<MetricRecord>();

    public List<RecordingActivityScope> Activities { get; } = new List<RecordingActivityScope>();

    public B3LogLevel MinimumLevel { get; set; } = B3LogLevel.Verbose;

    IB3Logger IB3Observability.Logger => this;

    IB3Metrics IB3Observability.Metrics => this;

    IB3Tracer IB3Observability.Tracer => this;

    public bool IsEnabled(B3LogLevel level) => level >= MinimumLevel;

    public void Log(B3LogLevel level, Exception? exception, string messageTemplate, params object?[] args) =>
        Logs.Add(new LogRecord(level, messageTemplate, exception, args));

    public void Count(string name, long delta = 1, IReadOnlyList<KeyValuePair<string, object?>>? tags = null) =>
        Metrics.Add(new MetricRecord(name, delta, IsCounter: true));

    public void Record(string name, double value, IReadOnlyList<KeyValuePair<string, object?>>? tags = null) =>
        Metrics.Add(new MetricRecord(name, value, IsCounter: false));

    public IB3ActivityScope StartActivity(string name)
    {
        var scope = new RecordingActivityScope(name);
        Activities.Add(scope);
        return scope;
    }
}

internal sealed class RecordingActivityScope : IB3ActivityScope
{
    public RecordingActivityScope(string name) => Name = name;

    public string Name { get; }

    public Dictionary<string, object?> Tags { get; } = new Dictionary<string, object?>();

    public bool Succeeded { get; private set; }

    public Exception? Failure { get; private set; }

    public bool Disposed { get; private set; }

    public void SetTag(string key, object? value) => Tags[key] = value;

    public void MarkSucceeded() => Succeeded = true;

    public void MarkFailed(Exception exception) => Failure = exception;

    public void Dispose() => Disposed = true;
}
