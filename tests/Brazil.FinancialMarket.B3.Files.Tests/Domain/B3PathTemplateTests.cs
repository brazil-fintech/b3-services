using System;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Tests.Domain;

public sealed class B3PathTemplateTests
{
    private static readonly TradeDate Date = new TradeDate(2026, 8, 28);

    [Theory]
    [InlineData("MediaCDI/{yyyyMMdd}.txt", "MediaCDI/20260828.txt")]
    [InlineData("{yyyy}/{MM}/{dd}/file.txt", "2026/08/28/file.txt")]
    [InlineData("arq/{ddMMyyyy}.csv", "arq/28082026.csv")]
    [InlineData("arq/{yyMMdd}.csv", "arq/260828.csv")]
    public void Resolve_substitutes_date_tokens(string template, string expected)
    {
        Assert.Equal(expected, new B3PathTemplate(template).Resolve(Date));
    }

    [Fact]
    public void Resolve_supports_single_character_tokens_as_custom_specifiers()
    {
        // '{d}' must mean "day of month", not the .NET standard short-date pattern.
        Assert.Equal("28", new B3PathTemplate("{d}").Resolve(Date));
        Assert.Equal("8", new B3PathTemplate("{M}").Resolve(Date));
    }

    [Fact]
    public void Resolve_returns_a_constant_template_unchanged()
    {
        Assert.Equal("Public/readme.txt", new B3PathTemplate("Public/readme.txt").Resolve(Date));
    }

    [Fact]
    public void Resolve_unescapes_doubled_braces_as_literals()
    {
        Assert.Equal("a{b}c", new B3PathTemplate("a{{b}}c").Resolve(Date));
        Assert.Equal("{20260828}", new B3PathTemplate("{{{yyyyMMdd}}}").Resolve(Date));
    }

    [Fact]
    public void HasDateTokens_reports_whether_the_path_varies_by_date()
    {
        Assert.True(new B3PathTemplate("{yyyyMMdd}.txt").HasDateTokens);
        Assert.False(new B3PathTemplate("readme.txt").HasDateTokens);
        Assert.False(new B3PathTemplate("a{{b}}c").HasDateTokens);
    }

    [Theory]
    [InlineData("{yyyyMMdd")]
    [InlineData("yyyyMMdd}")]
    [InlineData("{yyyy}{MM")]
    public void Constructor_rejects_unbalanced_braces(string template)
    {
        Assert.Throws<FormatException>(() => new B3PathTemplate(template));
    }

    [Fact]
    public void Constructor_rejects_an_empty_token()
    {
        Assert.Throws<FormatException>(() => new B3PathTemplate("file{}.txt"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_a_blank_template(string? template)
    {
        Assert.Throws<ArgumentException>(() => new B3PathTemplate(template!));
    }

    [Fact]
    public void Templates_normalise_backslashes_to_forward_slashes()
    {
        Assert.Equal("MediaCDI/20260828.txt", new B3PathTemplate(@"MediaCDI\{yyyyMMdd}.txt").Resolve(Date));
    }

    [Fact]
    public void Templates_are_implicitly_convertible_from_string()
    {
        B3PathTemplate template = "MediaCDI/{yyyyMMdd}.txt";

        Assert.Equal("MediaCDI/20260828.txt", template.Resolve(Date));
    }

    [Fact]
    public void ToString_returns_the_original_template()
    {
        Assert.Equal("MediaCDI/{yyyyMMdd}.txt", new B3PathTemplate("MediaCDI/{yyyyMMdd}.txt").ToString());
    }

    [Fact]
    public void Equality_is_structural_on_the_normalised_template()
    {
        Assert.Equal(new B3PathTemplate("a/{yyyy}"), new B3PathTemplate(@"a\{yyyy}"));
        Assert.NotEqual(new B3PathTemplate("a/{yyyy}"), new B3PathTemplate("a/{MM}"));
    }
}
