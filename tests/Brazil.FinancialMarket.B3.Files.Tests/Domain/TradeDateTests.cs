using System;
using System.Globalization;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Tests.Domain;

public sealed class TradeDateTests
{
    [Fact]
    public void Constructor_exposes_the_calendar_components()
    {
        var date = new TradeDate(2026, 8, 28);

        Assert.Equal(2026, date.Year);
        Assert.Equal(8, date.Month);
        Assert.Equal(28, date.Day);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(10000, 1, 1)]
    [InlineData(2026, 0, 1)]
    [InlineData(2026, 13, 1)]
    [InlineData(2026, 1, 0)]
    [InlineData(2026, 2, 30)]
    public void Constructor_rejects_dates_outside_the_gregorian_calendar(int year, int month, int day)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeDate(year, month, day));
    }

    [Fact]
    public void FromDateTime_ignores_the_time_component()
    {
        var date = TradeDate.FromDateTime(new DateTime(2026, 8, 28, 17, 45, 12, DateTimeKind.Utc));

        Assert.Equal(new TradeDate(2026, 8, 28), date);
    }

    [Fact]
    public void ToDateTime_returns_midnight_unspecified()
    {
        var value = new TradeDate(2026, 8, 28).ToDateTime();

        Assert.Equal(new DateTime(2026, 8, 28, 0, 0, 0, DateTimeKind.Unspecified), value);
        Assert.Equal(DateTimeKind.Unspecified, value.Kind);
    }

    [Fact]
    public void Equality_is_structural_and_hash_stable()
    {
        var a = new TradeDate(2026, 8, 28);
        var b = new TradeDate(2026, 8, 28);
        var c = new TradeDate(2026, 8, 29);

        Assert.True(a == b);
        Assert.False(a == c);
        Assert.True(a != c);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a.Equals((object)b));
        Assert.False(a.Equals("2026-08-28"));
    }

    [Fact]
    public void Comparison_orders_chronologically()
    {
        var earlier = new TradeDate(2026, 8, 28);
        var later = new TradeDate(2026, 9, 1);

        Assert.True(earlier < later);
        Assert.True(later > earlier);
        Assert.True(earlier <= new TradeDate(2026, 8, 28));
        Assert.True(later >= earlier);
        Assert.Equal(-1, Math.Sign(earlier.CompareTo(later)));
    }

    [Fact]
    public void AddDays_moves_across_month_boundaries()
    {
        Assert.Equal(new TradeDate(2026, 9, 1), new TradeDate(2026, 8, 31).AddDays(1));
        Assert.Equal(new TradeDate(2026, 8, 31), new TradeDate(2026, 9, 1).AddDays(-1));
    }

    [Fact]
    public void DayOfWeek_matches_the_gregorian_calendar()
    {
        Assert.Equal(DayOfWeek.Friday, new TradeDate(2026, 8, 28).DayOfWeek);
    }

    [Fact]
    public void ToString_is_round_trippable_iso_8601()
    {
        var date = new TradeDate(2026, 8, 28);

        Assert.Equal("2026-08-28", date.ToString());
        Assert.Equal(date, TradeDate.Parse("2026-08-28", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("28/08/2026")]
    [InlineData("")]
    [InlineData("not-a-date")]
    public void Parse_rejects_values_that_are_not_iso_dates(string candidate)
    {
        Assert.False(TradeDate.TryParse(candidate, CultureInfo.InvariantCulture, out _));
        Assert.Throws<FormatException>(() => TradeDate.Parse(candidate, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void MinValue_and_MaxValue_bound_the_representable_range()
    {
        Assert.Equal(new TradeDate(1, 1, 1), TradeDate.MinValue);
        Assert.Equal(new TradeDate(9999, 12, 31), TradeDate.MaxValue);
    }
}
