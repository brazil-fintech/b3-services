using System;
using System.Globalization;

namespace Brazil.FinancialMarket.B3.Files.Domain;

/// <summary>
/// A calendar date on the Brazilian financial market calendar, with no time-of-day and no time zone.
/// </summary>
/// <remarks>
/// <para>
/// B3/CETIP publish one file per business date and the date is part of the remote file name. Modelling
/// that date as a dedicated value object keeps the domain free of the ambiguity that <see cref="DateTime"/>
/// carries (a time component and a <see cref="DateTimeKind"/> that mean nothing here), and lets the library
/// expose the same type from <c>netstandard2.0</c>, where <c>System.DateOnly</c> does not exist.
/// </para>
/// </remarks>
public readonly struct TradeDate : IEquatable<TradeDate>, IComparable<TradeDate>, IComparable, IFormattable
{
    /// <summary>The round-trippable ISO 8601 format (<c>yyyy-MM-dd</c>) used by <see cref="ToString()"/> and <see cref="Parse(string, IFormatProvider)"/>.</summary>
    public const string IsoFormat = "yyyy-MM-dd";

    private readonly int _dayNumber;

    private TradeDate(int dayNumber, bool _) => _dayNumber = dayNumber;

    /// <summary>Initialises a new date from its Gregorian calendar components.</summary>
    /// <param name="year">The year, between 1 and 9999.</param>
    /// <param name="month">The month, between 1 and 12.</param>
    /// <param name="day">The day, between 1 and the number of days in <paramref name="month"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Any component falls outside the Gregorian calendar.</exception>
    public TradeDate(int year, int month, int day)
    {
        if (year < 1 || year > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, "Year must be between 1 and 9999.");
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be between 1 and 12.");
        }

        var daysInMonth = DateTime.DaysInMonth(year, month);
        if (day < 1 || day > daysInMonth)
        {
            throw new ArgumentOutOfRangeException(
                nameof(day),
                day,
                $"Day must be between 1 and {daysInMonth} for {year:D4}-{month:D2}.");
        }

        _dayNumber = (int)(new DateTime(year, month, day).Ticks / TimeSpan.TicksPerDay);
    }

    /// <summary>The earliest representable date, <c>0001-01-01</c>.</summary>
    public static TradeDate MinValue => new TradeDate(0, false);

    /// <summary>The latest representable date, <c>9999-12-31</c>.</summary>
    public static TradeDate MaxValue => new TradeDate(3652058, false);

    /// <summary>The year component.</summary>
    public int Year => ToDateTime().Year;

    /// <summary>The month component, 1-based.</summary>
    public int Month => ToDateTime().Month;

    /// <summary>The day-of-month component, 1-based.</summary>
    public int Day => ToDateTime().Day;

    /// <summary>The day of the week this date falls on.</summary>
    public DayOfWeek DayOfWeek => ToDateTime().DayOfWeek;

    /// <summary>The number of whole days since <c>0001-01-01</c>.</summary>
    public int DayNumber => _dayNumber;

    /// <summary>Whether this date falls on a Saturday or a Sunday.</summary>
    /// <remarks>
    /// This is a calendar check only. It says nothing about B3 holidays; a holiday calendar is a separate
    /// concern that callers supply, because it changes independently of this library.
    /// </remarks>
    public bool IsWeekend => DayOfWeek == DayOfWeek.Saturday || DayOfWeek == DayOfWeek.Sunday;

    /// <summary>Projects a <see cref="DateTime"/> onto its calendar date, discarding time and kind.</summary>
    public static TradeDate FromDateTime(DateTime value) =>
        new TradeDate((int)(value.Date.Ticks / TimeSpan.TicksPerDay), false);

    /// <summary>Projects a <see cref="DateTimeOffset"/> onto the calendar date of its local offset.</summary>
    public static TradeDate FromDateTimeOffset(DateTimeOffset value) => FromDateTime(value.Date);

#if NET6_0_OR_GREATER
    /// <summary>Converts from the BCL <see cref="DateOnly"/> type.</summary>
    public static TradeDate FromDateOnly(DateOnly value) => new TradeDate(value.DayNumber, false);

    /// <summary>Converts to the BCL <see cref="DateOnly"/> type.</summary>
    public DateOnly ToDateOnly() => DateOnly.FromDayNumber(_dayNumber);
#endif

    /// <summary>Converts to a <see cref="DateTime"/> at midnight with <see cref="DateTimeKind.Unspecified"/>.</summary>
    public DateTime ToDateTime() => new DateTime(_dayNumber * TimeSpan.TicksPerDay, DateTimeKind.Unspecified);

    /// <summary>Returns the date <paramref name="days"/> days after this one (negative moves backwards).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The result falls outside the representable range.</exception>
    public TradeDate AddDays(int days)
    {
        var target = _dayNumber + (long)days;
        if (target < 0 || target > MaxValue._dayNumber)
        {
            throw new ArgumentOutOfRangeException(nameof(days), days, "The resulting date is outside the representable range.");
        }

        return new TradeDate((int)target, false);
    }

    /// <summary>Returns the date <paramref name="months"/> months after this one (negative moves backwards).</summary>
    public TradeDate AddMonths(int months) => FromDateTime(ToDateTime().AddMonths(months));

    /// <summary>Returns the date <paramref name="years"/> years after this one (negative moves backwards).</summary>
    public TradeDate AddYears(int years) => FromDateTime(ToDateTime().AddYears(years));

    /// <summary>Parses an ISO 8601 <c>yyyy-MM-dd</c> date.</summary>
    /// <exception cref="FormatException"><paramref name="value"/> is not an ISO 8601 date.</exception>
    public static TradeDate Parse(string value, IFormatProvider? provider = null)
    {
        if (!TryParse(value, provider, out var parsed))
        {
            throw new FormatException($"'{value}' is not a valid ISO 8601 date (expected {IsoFormat}).");
        }

        return parsed;
    }

    /// <summary>Attempts to parse an ISO 8601 <c>yyyy-MM-dd</c> date.</summary>
    public static bool TryParse(string? value, IFormatProvider? provider, out TradeDate result)
    {
        if (DateTime.TryParseExact(
                value,
                IsoFormat,
                provider ?? CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            result = FromDateTime(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <inheritdoc />
    public bool Equals(TradeDate other) => _dayNumber == other._dayNumber;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TradeDate other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _dayNumber;

    /// <inheritdoc />
    public int CompareTo(TradeDate other) => _dayNumber.CompareTo(other._dayNumber);

    /// <inheritdoc />
    public int CompareTo(object? obj) => obj switch
    {
        null => 1,
        TradeDate other => CompareTo(other),
        _ => throw new ArgumentException($"Object must be of type {nameof(TradeDate)}.", nameof(obj)),
    };

    /// <summary>Formats the date as ISO 8601 (<c>yyyy-MM-dd</c>).</summary>
    public override string ToString() => ToString(IsoFormat, CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public string ToString(string? format, IFormatProvider? formatProvider) =>
        ToDateTime().ToString(
            string.IsNullOrEmpty(format) ? IsoFormat : format,
            formatProvider ?? CultureInfo.InvariantCulture);

    /// <summary>Structural equality.</summary>
    public static bool operator ==(TradeDate left, TradeDate right) => left.Equals(right);

    /// <summary>Structural inequality.</summary>
    public static bool operator !=(TradeDate left, TradeDate right) => !left.Equals(right);

    /// <summary>Chronological ordering.</summary>
    public static bool operator <(TradeDate left, TradeDate right) => left._dayNumber < right._dayNumber;

    /// <summary>Chronological ordering.</summary>
    public static bool operator >(TradeDate left, TradeDate right) => left._dayNumber > right._dayNumber;

    /// <summary>Chronological ordering.</summary>
    public static bool operator <=(TradeDate left, TradeDate right) => left._dayNumber <= right._dayNumber;

    /// <summary>Chronological ordering.</summary>
    public static bool operator >=(TradeDate left, TradeDate right) => left._dayNumber >= right._dayNumber;
}
