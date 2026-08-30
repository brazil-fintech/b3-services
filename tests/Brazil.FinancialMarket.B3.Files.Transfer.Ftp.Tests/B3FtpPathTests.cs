using System;
using Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp.Tests;

public sealed class B3FtpPathTests
{
    [Theory]
    [InlineData("Public", "MediaCDI/20260828.txt", "Public/MediaCDI/20260828.txt")]
    [InlineData("/Public/", "/MediaCDI/f.txt", "Public/MediaCDI/f.txt")]
    [InlineData("", "MediaCDI/f.txt", "MediaCDI/f.txt")]
    [InlineData("Public", "", "Public")]
    [InlineData(null, null, "")]
    [InlineData("/", "/", "")]
    [InlineData(@"Public\sub", @"a\b.txt", "Public/sub/a/b.txt")]
    public void Combine_joins_with_exactly_one_separator(string? left, string? right, string expected)
    {
        Assert.Equal(expected, B3FtpPath.Combine(left, right));
    }

    [Theory]
    [InlineData("  /Public/  ", "Public")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void Normalise_strips_separators_and_whitespace(string? path, string expected)
    {
        Assert.Equal(expected, B3FtpPath.Normalise(path));
    }

    [Fact]
    public void BuildUri_composes_host_root_and_path()
    {
        var uri = B3FtpPath.BuildUri("ftp-t.cetip.com.br", 0, "/Public", "MediaCDI/20260828.txt");

        Assert.Equal("ftp://ftp-t.cetip.com.br/Public/MediaCDI/20260828.txt", uri.AbsoluteUri);
        Assert.Equal(21, uri.Port);
    }

    [Fact]
    public void BuildUri_honours_an_explicit_port()
    {
        var uri = B3FtpPath.BuildUri("localhost", 2121, null, "f.txt");

        Assert.Equal("ftp://localhost:2121/f.txt", uri.AbsoluteUri);
    }

    [Fact]
    public void BuildUri_rejects_a_blank_host()
    {
        Assert.Throws<ArgumentException>(() => B3FtpPath.BuildUri(" ", 0, "/Public", "f.txt"));
    }
}
