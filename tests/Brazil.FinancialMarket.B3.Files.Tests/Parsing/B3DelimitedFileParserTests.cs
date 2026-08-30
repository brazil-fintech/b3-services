using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Tests.Fakes;

namespace Brazil.FinancialMarket.B3.Files.Tests.Parsing;

public sealed class B3DelimitedFileParserTests
{
    private static async Task<List<B3DelimitedRecord>> ParseAsync(string content, B3TextFileOptions? options = null)
    {
        var parser = new B3DelimitedFileParser(options ?? new B3TextFileOptions());
        var records = new List<B3DelimitedRecord>();

        using var stream = StreamHelpers.ToStream(content);
        await foreach (var record in parser.ParseAsync(stream, StreamHelpers.Context()))
        {
            records.Add(record);
        }

        return records;
    }

    [Fact]
    public async Task Splits_semicolon_delimited_lines_by_default()
    {
        var records = await ParseAsync("A;B;C\nD;E;F");

        Assert.Equal(2, records.Count);
        Assert.Equal(new[] { "A", "B", "C" }, records[0].Fields);
        Assert.Equal(new[] { "D", "E", "F" }, records[1].Fields);
    }

    [Fact]
    public async Task Honours_a_custom_delimiter()
    {
        var records = await ParseAsync("A,B\nC,D", new B3TextFileOptions { Delimiter = ',' });

        Assert.Equal(new[] { "A", "B" }, records[0].Fields);
    }

    [Fact]
    public async Task Handles_crlf_lf_and_a_missing_final_newline()
    {
        var records = await ParseAsync("A;B\r\nC;D\nE;F");

        Assert.Equal(3, records.Count);
        Assert.Equal("E", records[2][0]);
    }

    [Fact]
    public async Task Skips_blank_lines_by_default()
    {
        var records = await ParseAsync("A;B\n\n   \nC;D\n");

        Assert.Equal(2, records.Count);
    }

    [Fact]
    public async Task Numbers_lines_from_one_using_physical_position()
    {
        var records = await ParseAsync("A;B\n\nC;D");

        Assert.Equal(1, records[0].LineNumber);
        Assert.Equal(3, records[1].LineNumber);
    }

    [Fact]
    public async Task Skips_leading_lines_when_asked()
    {
        var records = await ParseAsync(
            "GARBAGE\nMORE GARBAGE\nA;B",
            new B3TextFileOptions { SkipLeadingLines = 2 });

        Assert.Single(records);
        Assert.Equal("A", records[0][0]);
    }

    [Fact]
    public async Task Uses_the_header_row_for_named_field_access()
    {
        var records = await ParseAsync(
            "DATA;TAXA\n2026-08-28;13.90",
            new B3TextFileOptions { HasHeaderRow = true });

        Assert.Single(records);
        Assert.Equal("2026-08-28", records[0]["DATA"]);
        Assert.Equal("13.90", records[0]["TAXA"]);
        Assert.Equal(new[] { "DATA", "TAXA" }, records[0].Columns);
    }

    [Fact]
    public async Task Header_lookup_is_case_insensitive_and_trimmed()
    {
        var records = await ParseAsync(
            " Data ; Taxa \n2026-08-28;13.90",
            new B3TextFileOptions { HasHeaderRow = true });

        Assert.Equal("13.90", records[0]["TAXA"]);
    }

    [Fact]
    public async Task Drops_the_configured_number_of_trailer_lines()
    {
        var records = await ParseAsync(
            "A;B\nC;D\n99;TRAILER",
            new B3TextFileOptions { TrailerLines = 1 });

        Assert.Equal(2, records.Count);
        Assert.Equal("C", records[1][0]);
    }

    [Fact]
    public async Task Drops_multiple_trailer_lines()
    {
        var records = await ParseAsync(
            "A;B\nC;D\nE;F\nT1;x\nT2;y",
            new B3TextFileOptions { TrailerLines = 2 });

        Assert.Equal(3, records.Count);
        Assert.Equal("E", records[2][0]);
    }

    [Fact]
    public async Task Yields_nothing_when_the_file_holds_only_trailer_lines()
    {
        Assert.Empty(await ParseAsync("T1;x", new B3TextFileOptions { TrailerLines = 1 }));
    }

    [Fact]
    public async Task Skips_comment_lines_when_a_prefix_is_configured()
    {
        var records = await ParseAsync(
            "# header comment\nA;B",
            new B3TextFileOptions { CommentPrefix = "#" });

        Assert.Single(records);
    }

    [Fact]
    public async Task Trims_field_whitespace_when_asked()
    {
        var padded = await ParseAsync("  A  ;  B  ", new B3TextFileOptions { TrimFields = true });
        var raw = await ParseAsync("  A  ;  B  ", new B3TextFileOptions { TrimFields = false });

        Assert.Equal("A", padded[0][0]);
        Assert.Equal("  A  ", raw[0][0]);
    }

    [Fact]
    public async Task Preserves_the_raw_line()
    {
        var records = await ParseAsync("A;B;C");

        Assert.Equal("A;B;C", records[0].RawLine);
    }

    [Fact]
    public async Task Reading_an_out_of_range_index_reports_the_line()
    {
        var records = await ParseAsync("A;B");

        var ex = Assert.Throws<B3ParseException>(() => records[0][5]);
        Assert.Equal(1, ex.LineNumber);
        Assert.Equal("Public/sample.txt", ex.RemotePath);
    }

    [Fact]
    public async Task Reading_an_unknown_column_reports_the_available_columns()
    {
        var records = await ParseAsync("DATA;TAXA\nx;y", new B3TextFileOptions { HasHeaderRow = true });

        var ex = Assert.Throws<B3ParseException>(() => records[0]["MISSING"]);
        Assert.Contains("DATA", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Named_access_without_a_header_row_is_rejected()
    {
        var records = await ParseAsync("A;B");

        Assert.Throws<B3ParseException>(() => records[0]["A"]);
    }

    [Fact]
    public async Task An_empty_file_yields_no_records()
    {
        Assert.Empty(await ParseAsync(string.Empty));
        Assert.Empty(await ParseAsync("\n\n"));
    }

    [Fact]
    public async Task A_header_only_file_yields_no_records()
    {
        Assert.Empty(await ParseAsync("DATA;TAXA", new B3TextFileOptions { HasHeaderRow = true }));
    }

    [Fact]
    public async Task Reads_latin1_accented_text_correctly()
    {
        var records = await ParseAsync("DEBÊNTURE;AÇÃO");

        Assert.Equal("DEBÊNTURE", records[0][0]);
        Assert.Equal("AÇÃO", records[0][1]);
    }

    [Fact]
    public async Task Enforces_a_minimum_field_count_when_configured()
    {
        var ex = await Assert.ThrowsAsync<B3ParseException>(
            () => ParseAsync("A;B\nC", new B3TextFileOptions { MinimumFieldCount = 2 }));

        Assert.Equal(2, ex.LineNumber);
    }

    [Fact]
    public void Options_reject_a_negative_skip_count()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new B3TextFileOptions { SkipLeadingLines = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new B3TextFileOptions { TrailerLines = -1 });
    }

    [Fact]
    public async Task Cancellation_stops_the_enumeration()
    {
        using var cts = new System.Threading.CancellationTokenSource();
        var parser = new B3DelimitedFileParser();
        using var stream = StreamHelpers.ToStream(string.Join("\n", Enumerable.Range(0, 100).Select(i => $"{i};x")));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in parser.ParseAsync(stream, StreamHelpers.Context(), cts.Token))
            {
                cts.Cancel();
            }
        });
    }
}
