using System;
using Brazil.FinancialMarket.B3.Files.Parsing;

namespace Brazil.FinancialMarket.B3.Files.Tests.Parsing;

public sealed class B3NumberFormatTests
{
    [Theory]
    [InlineData("1234.56", 1234.56)]
    [InlineData("1234,56", 1234.56)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("1.234.567,89", 1234567.89)]
    [InlineData("-13.90", -13.90)]
    [InlineData("+13,90", 13.90)]
    [InlineData("  13.90  ", 13.90)]
    [InlineData("0", 0)]
    [InlineData("13", 13)]
    public void ParseDecimal_accepts_invariant_and_brazilian_forms(string text, double expected)
    {
        Assert.Equal((decimal)expected, B3NumberFormat.ParseDecimal(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    public void ParseDecimal_rejects_non_numeric_text(string text)
    {
        Assert.Throws<FormatException>(() => B3NumberFormat.ParseDecimal(text));
        Assert.False(B3NumberFormat.TryParseDecimal(text, out _));
    }

    [Theory]
    [InlineData("01390000", 5, 13.90000)]
    [InlineData("000000058975598", 8, 0.58975598)]
    [InlineData("1", 2, 0.01)]
    [InlineData("100", 2, 1.00)]
    [InlineData("0", 4, 0)]
    [InlineData("-500", 2, -5.00)]
    public void ParseImpliedDecimal_shifts_the_decimal_point_left(string text, int places, double expected)
    {
        Assert.Equal((decimal)expected, B3NumberFormat.ParseImpliedDecimal(text, places));
    }

    [Fact]
    public void ParseImpliedDecimal_with_zero_places_is_the_integer_itself()
    {
        Assert.Equal(1390000m, B3NumberFormat.ParseImpliedDecimal("01390000", 0));
    }

    [Fact]
    public void ParseImpliedDecimal_tolerates_surrounding_whitespace()
    {
        Assert.Equal(13.90000m, B3NumberFormat.ParseImpliedDecimal(" 01390000 \r\n", 5));
    }

    [Theory]
    [InlineData("13.90")]
    [InlineData("abc")]
    [InlineData("")]
    public void ParseImpliedDecimal_rejects_anything_but_digits(string text)
    {
        Assert.Throws<FormatException>(() => B3NumberFormat.ParseImpliedDecimal(text, 5));
    }

    [Fact]
    public void ParseImpliedDecimal_rejects_a_negative_scale()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => B3NumberFormat.ParseImpliedDecimal("100", -1));
    }

    [Fact]
    public void ParseImpliedDecimal_preserves_full_precision_for_long_values()
    {
        Assert.Equal(123456789012.345678m, B3NumberFormat.ParseImpliedDecimal("123456789012345678", 6));
    }
}
