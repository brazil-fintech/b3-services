using System;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Time;

/// <summary>
/// The time port. Injecting it keeps "today" deterministic in tests and lets a host align the library with
/// a market calendar service that may not agree with the machine clock.
/// </summary>
public interface IB3Clock
{
    /// <summary>The current instant, in UTC.</summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>Today's date in the exchange's time zone (America/Sao_Paulo).</summary>
    TradeDate Today { get; }
}
