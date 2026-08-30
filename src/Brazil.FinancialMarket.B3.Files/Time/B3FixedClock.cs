using System;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Time;

/// <summary>A clock frozen at a chosen instant, for tests and for replaying a historical run.</summary>
public sealed class B3FixedClock : IB3Clock
{
    /// <summary>Initialises a clock frozen at <paramref name="utcNow"/>.</summary>
    /// <param name="utcNow">The instant to report.</param>
    /// <param name="today">The date to report, or null to derive it from <paramref name="utcNow"/>.</param>
    public B3FixedClock(DateTimeOffset utcNow, TradeDate? today = null)
    {
        UtcNow = utcNow;
        Today = today ?? TradeDate.FromDateTime(utcNow.UtcDateTime);
    }

    /// <inheritdoc />
    public DateTimeOffset UtcNow { get; }

    /// <inheritdoc />
    public TradeDate Today { get; }
}
