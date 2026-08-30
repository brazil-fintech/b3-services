using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Tests.Fakes;

namespace Brazil.FinancialMarket.B3.Files.Tests.Parsing;

public sealed class B3FixedWidthLayoutTests
{
    [Fact]
    public void Builder_assigns_consecutive_offsets()
    {
        var layout = B3FixedWidthLayout.Create()
            .Field("CODIGO", 8)
            .Field("NOME", 20)
            .Field("TAXA", 10)
            .Build();

        Assert.Equal(0, layout["CODIGO"].Offset);
        Assert.Equal(8, layout["NOME"].Offset);
        Assert.Equal(28, layout["TAXA"].Offset);
        Assert.Equal(38, layout.RecordLength);
    }

    [Fact]
    public void Builder_can_skip_filler_positions()
    {
        var layout = B3FixedWidthLayout.Create()
            .Field("A", 2)
            .Skip(3)
            .Field("B", 2)
            .Build();

        Assert.Equal(5, layout["B"].Offset);
        Assert.Equal(7, layout.RecordLength);
        Assert.Equal(2, layout.Fields.Count);
    }

    [Fact]
    public void Builder_accepts_explicit_offsets()
    {
        var layout = B3FixedWidthLayout.Create()
            .FieldAt("B", offset: 10, length: 4)
            .FieldAt("A", offset: 0, length: 4)
            .Build();

        Assert.Equal(10, layout["B"].Offset);
        Assert.Equal(14, layout.RecordLength);
    }

    [Fact]
    public void Builder_rejects_duplicate_field_names()
    {
        Assert.Throws<ArgumentException>(() => B3FixedWidthLayout.Create().Field("A", 2).Field("a", 2).Build());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Builder_rejects_a_non_positive_length(int length)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => B3FixedWidthLayout.Create().Field("A", length));
    }

    [Fact]
    public void Builder_rejects_an_empty_layout()
    {
        Assert.Throws<InvalidOperationException>(() => B3FixedWidthLayout.Create().Build());
    }

    [Fact]
    public void Layout_reports_an_unknown_field()
    {
        var layout = B3FixedWidthLayout.Create().Field("A", 2).Build();

        Assert.Throws<KeyNotFoundException>(() => layout["ZZZ"]);
        Assert.False(layout.Contains("ZZZ"));
        Assert.True(layout.Contains("a"));
    }
}

public sealed class B3FixedWidthFileParserTests
{
    private static readonly B3FixedWidthLayout Layout = B3FixedWidthLayout.Create()
        .Field("CODIGO", 6)
        .Field("NOME", 10)
        .Field("TAXA", 8)
        .Build();

    private static async Task<List<B3FixedWidthRecord>> ParseAsync(string content, B3TextFileOptions? options = null)
    {
        var parser = new B3FixedWidthFileParser(Layout, options);
        var records = new List<B3FixedWidthRecord>();

        using var stream = StreamHelpers.ToStream(content);
        await foreach (var record in parser.ParseAsync(stream, StreamHelpers.Context()))
        {
            records.Add(record);
        }

        return records;
    }

    [Fact]
    public async Task Slices_a_line_by_offset_and_length()
    {
        var records = await ParseAsync("CDB001PETROBRAS 01390000");

        Assert.Single(records);
        Assert.Equal("CDB001", records[0]["CODIGO"]);
        Assert.Equal("PETROBRAS", records[0]["NOME"]);
        Assert.Equal("01390000", records[0]["TAXA"]);
    }

    [Fact]
    public async Task Trims_padding_by_default_but_keeps_it_when_asked()
    {
        var trimmed = await ParseAsync("CDB001PETROBRAS 01390000");
        var raw = await ParseAsync("CDB001PETROBRAS 01390000", new B3TextFileOptions { TrimFields = false });

        Assert.Equal("PETROBRAS", trimmed[0]["NOME"]);
        Assert.Equal("PETROBRAS ", raw[0]["NOME"]);
    }

    [Fact]
    public async Task Reads_implied_decimals_from_a_slice()
    {
        var records = await ParseAsync("CDB001PETROBRAS 01390000");

        Assert.Equal(13.90000m, records[0].GetImpliedDecimal("TAXA", 5));
    }

    [Fact]
    public async Task A_line_shorter_than_the_layout_is_rejected()
    {
        var ex = await Assert.ThrowsAsync<B3ParseException>(() => ParseAsync("CDB001SHORT"));

        Assert.Equal(1, ex.LineNumber);
        Assert.Contains("24", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_longer_line_is_accepted_and_the_excess_ignored()
    {
        var records = await ParseAsync("CDB001PETROBRAS 01390000TRAILING JUNK");

        Assert.Equal("01390000", records[0]["TAXA"]);
    }

    [Fact]
    public async Task Reading_an_unknown_field_names_the_available_fields()
    {
        var records = await ParseAsync("CDB001PETROBRAS 01390000");

        var ex = Assert.Throws<B3ParseException>(() => records[0]["MISSING"]);
        Assert.Contains("CODIGO", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Honours_header_and_trailer_framing()
    {
        var records = await ParseAsync(
            "HEADER RECORD IGNORED HERE\nCDB001PETROBRAS 01390000\nTRAILER LINE IGNORED HERE",
            new B3TextFileOptions { SkipLeadingLines = 1, TrailerLines = 1 });

        Assert.Single(records);
        Assert.Equal("CDB001", records[0]["CODIGO"]);
    }

    [Fact]
    public void Constructor_rejects_a_null_layout()
    {
        Assert.Throws<ArgumentNullException>(() => new B3FixedWidthFileParser(null!));
    }
}
