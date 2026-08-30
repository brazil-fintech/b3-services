using System;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Time;

/// <summary>
/// The default clock: system time, with "today" resolved in the exchange's time zone.
/// </summary>
/// <remarks>
/// Resolving the date in America/Sao_Paulo rather than the machine's local zone matters for any host
/// running in UTC or abroad: at 22:00 in São Paulo it is already tomorrow in UTC, and a worker asking for
/// "today's file" would request one that does not exist.
/// </remarks>
public sealed class B3SystemClock : IB3Clock
{
    private static readonly TimeSpan SaoPauloStandardOffset = TimeSpan.FromHours(-3);
    private readonly TimeZoneInfo? _exchangeTimeZone;

    /// <summary>Initialises a clock using the exchange time zone.</summary>
    public B3SystemClock() => _exchangeTimeZone = ResolveExchangeTimeZone();

    /// <summary>The shared instance.</summary>
    public static B3SystemClock Instance { get; } = new B3SystemClock();

    /// <inheritdoc />
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    /// <inheritdoc />
    public TradeDate Today
    {
        get
        {
            var now = UtcNow;

            // Brazil abolished daylight saving in 2019, so the fixed -03:00 fallback is correct today and
            // only degrades if it is ever reinstated while the tz database is also unavailable.
            var local = _exchangeTimeZone is null
                ? now.ToOffset(SaoPauloStandardOffset)
                : TimeZoneInfo.ConvertTime(now, _exchangeTimeZone);

            return new TradeDate(local.Year, local.Month, local.Day);
        }
    }

    private static TimeZoneInfo? ResolveExchangeTimeZone()
    {
        foreach (var id in new[] { "America/Sao_Paulo", "E. South America Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                // Try the next identifier; the platform may only know Windows or only IANA ids.
            }
            catch (InvalidTimeZoneException)
            {
                // A corrupt tz entry is no better than a missing one.
            }
        }

        return null;
    }
}
