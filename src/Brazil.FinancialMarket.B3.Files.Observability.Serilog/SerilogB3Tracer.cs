using System;
using System.Collections.Generic;
using System.Diagnostics;
using Brazil.FinancialMarket.B3.Files.Observability;
using Serilog.Events;
using SerilogILogger = Serilog.ILogger;

namespace Brazil.FinancialMarket.B3.Files.Observability.Serilog;

/// <summary>
/// A tracer that records each operation as a pair of Serilog events with its duration and tags.
/// </summary>
/// <remarks>
/// This is not distributed tracing and does not pretend to be — there is no trace id and no propagation.
/// It exists for the common case of a worker that has Serilog and no tracing backend, where a timed,
/// tagged log line is the whole of the observability budget. A host that runs OpenTelemetry should
/// implement <see cref="IB3Tracer"/> over <c>ActivitySource</c> instead.
/// </remarks>
public sealed class SerilogB3Tracer : IB3Tracer
{
    private readonly SerilogILogger _logger;
    private readonly LogEventLevel _level;

    /// <summary>Initialises a tracer.</summary>
    /// <param name="logger">The Serilog logger to write to.</param>
    /// <param name="level">The level activity events are written at. Defaults to <see cref="LogEventLevel.Debug"/>.</param>
    public SerilogB3Tracer(SerilogILogger logger, LogEventLevel level = LogEventLevel.Debug)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _level = level;
    }

    /// <inheritdoc />
    public IB3ActivityScope StartActivity(string name) => new Scope(_logger, _level, name);

    private sealed class Scope : IB3ActivityScope
    {
        private readonly SerilogILogger _logger;
        private readonly LogEventLevel _level;
        private readonly string _name;
        private readonly Stopwatch _stopwatch;
        private readonly Dictionary<string, object?> _tags = new Dictionary<string, object?>(StringComparer.Ordinal);
        private Exception? _failure;
        private bool _disposed;

        public Scope(SerilogILogger logger, LogEventLevel level, string name)
        {
            _logger = logger;
            _level = level;
            _name = name;
            _stopwatch = Stopwatch.StartNew();
        }

        public void SetTag(string key, object? value)
        {
            if (!string.IsNullOrEmpty(key))
            {
                _tags[key] = value;
            }
        }

        public void MarkSucceeded() => _failure = null;

        public void MarkFailed(Exception exception) => _failure = exception;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _stopwatch.Stop();

            var enriched = _logger;
            foreach (var tag in _tags)
            {
                enriched = enriched.ForContext(tag.Key, tag.Value, destructureObjects: true);
            }

            if (_failure is null)
            {
                enriched.Write(_level, "{Activity} completed in {ElapsedMs}ms", _name, _stopwatch.ElapsedMilliseconds);
            }
            else
            {
                enriched.Write(
                    LogEventLevel.Error,
                    _failure,
                    "{Activity} failed after {ElapsedMs}ms",
                    _name,
                    _stopwatch.ElapsedMilliseconds);
            }
        }
    }
}
