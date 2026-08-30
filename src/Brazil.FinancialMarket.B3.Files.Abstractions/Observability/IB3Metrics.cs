using System.Collections.Generic;

namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>
/// The metrics port. Implement it to publish library counters and histograms to the host's metric system
/// (<c>System.Diagnostics.Metrics</c>, prometheus-net, App Metrics, and so on).
/// </summary>
public interface IB3Metrics
{
    /// <summary>Adds <paramref name="delta"/> to a monotonically increasing counter.</summary>
    /// <param name="name">The counter name, for example <c>b3.files.downloads</c>.</param>
    /// <param name="delta">The amount to add.</param>
    /// <param name="tags">Dimensions to attach to the measurement.</param>
    void Count(string name, long delta = 1, IReadOnlyList<KeyValuePair<string, object?>>? tags = null);

    /// <summary>Records a single observation in a distribution.</summary>
    /// <param name="name">The histogram name, for example <c>b3.files.download.duration.ms</c>.</param>
    /// <param name="value">The observed value.</param>
    /// <param name="tags">Dimensions to attach to the measurement.</param>
    void Record(string name, double value, IReadOnlyList<KeyValuePair<string, object?>>? tags = null);
}
