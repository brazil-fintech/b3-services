using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Domain.MarketData;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Tests.Fakes;

namespace Brazil.FinancialMarket.B3.Files.Tests.Parsing;

public sealed class B3ParsersTests
{
    private static async Task<List<T>> DrainAsync<T>(IB3FileParser<T> parser, string content)
    {
        using var stream = StreamHelpers.ToStream(content);
        var results = new List<T>();

        await foreach (var item in parser.ParseAsync(stream, StreamHelpers.Context()))
        {
            results.Add(item);
        }

        return results;
    }

    [Fact]
    public async Task SingleValue_reads_the_only_line_of_the_file()
    {
        var parser = B3Parsers.SingleValue(static (text, context) =>
            new B3ScalarValue(context.Date, B3NumberFormat.ParseImpliedDecimal(text, 5), text));

        var results = await DrainAsync(parser, "01390000\n");

        Assert.Equal(13.90000m, Assert.Single(results).Value);
        Assert.Equal("01390000", results[0].RawText);
    }

    [Fact]
    public async Task SingleValue_yields_nothing_for_an_empty_file()
    {
        var parser = B3Parsers.SingleValue(static (text, context) => new B3ScalarValue(context.Date, 0m, text));

        Assert.Empty(await DrainAsync(parser, "   \n\n"));
    }

    [Fact]
    public async Task SingleValue_rejects_a_file_with_more_than_one_data_line()
    {
        var parser = B3Parsers.SingleValue(static (text, context) => new B3ScalarValue(context.Date, 0m, text));

        var ex = await Assert.ThrowsAsync<B3ParseException>(() => DrainAsync(parser, "01390000\n01400000"));
        Assert.Equal(2, ex.LineNumber);
    }

    [Fact]
    public async Task SingleValue_wraps_a_conversion_failure_with_the_line_position()
    {
        var parser = B3Parsers.SingleValue(static (text, _) => B3NumberFormat.ParseImpliedDecimal(text, 5));

        var ex = await Assert.ThrowsAsync<B3ParseException>(() => DrainAsync(parser, "NOT-A-NUMBER"));
        Assert.Equal(1, ex.LineNumber);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task Delimited_projection_maps_each_row()
    {
        var parser = B3Parsers.Delimited(
            static row => new CdiAverageRate(row.GetDate(0, "yyyyMMdd"), row.GetDecimal(1)));

        var results = await DrainAsync(parser, "20260828;13,90\n20260831;13,85");

        Assert.Equal(new TradeDate(2026, 8, 28), results[0].Date);
        Assert.Equal(13.85m, results[1].AnnualRatePercent);
    }

    [Fact]
    public async Task FixedWidth_projection_maps_each_row()
    {
        var layout = B3FixedWidthLayout.Create().Field("DATA", 8).Field("TAXA", 8).Build();
        var parser = B3Parsers.FixedWidth(
            layout,
            static row => new CdiAverageRate(row.GetDate("DATA", "yyyyMMdd"), row.GetImpliedDecimal("TAXA", 5)));

        var results = await DrainAsync(parser, "2026082801390000");

        Assert.Equal(13.90000m, Assert.Single(results).AnnualRatePercent);
    }

    [Fact]
    public async Task Projection_can_drop_rows_by_returning_no_value()
    {
        var parser = B3Parsers.Delimited(
            static row => row[0].StartsWith("KEEP", StringComparison.Ordinal)
                ? row[1]
                : null);

        var results = await DrainAsync(parser, "KEEP;a\nDROP;b\nKEEP;c");

        Assert.Equal(new[] { "a", "c" }, results);
    }

    [Fact]
    public async Task Projection_receives_the_parse_context()
    {
        var parser = B3Parsers.Delimited(static (row, context) => $"{context.Date}|{row[0]}");

        var results = await DrainAsync(parser, "x");

        Assert.Equal("2026-08-28|x", Assert.Single(results));
    }

    [Fact]
    public async Task Delegate_parser_adapts_an_arbitrary_reader()
    {
        var parser = B3Parsers.Create<int>(static (stream, context, cancellationToken) =>
            Enumerate(stream.Length));

        var results = await DrainAsync(parser, "abcd");

        Assert.Equal(new[] { 4 }, results);

        static async IAsyncEnumerable<int> Enumerate(long length)
        {
            await Task.Yield();
            yield return (int)length;
        }
    }

    [Fact]
    public void Factories_reject_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => B3Parsers.SingleValue<int>((Func<string, int>)null!));
        Assert.Throws<ArgumentNullException>(() => B3Parsers.Delimited<int>((Func<B3DelimitedRecord, int>)null!));
        Assert.Throws<ArgumentNullException>(() => B3Parsers.Create<int>(null!));
    }

    [Fact]
    public async Task Projection_wraps_an_unexpected_exception_as_a_parse_error()
    {
        var parser = B3Parsers.Delimited<string>(static _ => throw new InvalidOperationException("boom"));

        var ex = await Assert.ThrowsAsync<B3ParseException>(() => DrainAsync(parser, "a;b"));
        Assert.Equal(1, ex.LineNumber);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Fact]
    public async Task Projection_lets_a_parse_error_from_the_row_bubble_unchanged()
    {
        var parser = B3Parsers.Delimited(static row => row.GetInt32(0));

        var ex = await Assert.ThrowsAsync<B3ParseException>(() => DrainAsync(parser, "not-a-number"));
        Assert.Contains("not an integer", ex.Message, StringComparison.Ordinal);
    }
}
