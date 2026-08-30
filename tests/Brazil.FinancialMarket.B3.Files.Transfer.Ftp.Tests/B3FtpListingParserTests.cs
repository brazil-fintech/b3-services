using System;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp.Tests;

public sealed class B3FtpListingParserTests
{
    private static B3RemoteEntry? Parse(string line, string directory = "Public") =>
        B3FtpListingParser.ParseLine(line, directory, new DateTimeOffset(2026, 8, 30, 0, 0, 0, TimeSpan.Zero));

    // ---- Unix / vsftpd style ----------------------------------------------

    [Fact]
    public void Parses_a_unix_file_entry()
    {
        var entry = Parse("-rw-r--r--    1 ftp      ftp          1024 Aug 28 10:30 20260828.txt");

        Assert.NotNull(entry);
        Assert.Equal("20260828.txt", entry!.Name);
        Assert.Equal("Public/20260828.txt", entry.FullPath);
        Assert.Equal(B3RemoteEntryKind.File, entry.Kind);
        Assert.Equal(1024, entry.Length);
    }

    [Fact]
    public void Parses_a_unix_directory_entry()
    {
        var entry = Parse("drwxr-xr-x    2 ftp      ftp          4096 Aug 28 10:30 MediaCDI");

        Assert.Equal(B3RemoteEntryKind.Directory, entry!.Kind);
        Assert.Equal("MediaCDI", entry.Name);
        Assert.Null(entry.Length);
    }

    [Fact]
    public void Parses_a_unix_symlink_entry_and_strips_the_target()
    {
        var entry = Parse("lrwxrwxrwx    1 ftp      ftp            11 Aug 28 10:30 latest.txt -> 20260828.txt");

        Assert.Equal(B3RemoteEntryKind.SymbolicLink, entry!.Kind);
        Assert.Equal("latest.txt", entry.Name);
    }

    [Fact]
    public void A_unix_timestamp_with_a_time_is_dated_in_the_current_year()
    {
        var entry = Parse("-rw-r--r--    1 ftp      ftp          1024 Aug 28 10:30 f.txt");

        Assert.Equal(new DateTimeOffset(2026, 8, 28, 10, 30, 0, TimeSpan.Zero), entry!.LastModifiedUtc);
    }

    [Fact]
    public void A_unix_timestamp_in_the_future_is_rolled_back_a_year()
    {
        // Listings omit the year for recent files, so a month later than "now" must be last year's.
        var entry = Parse("-rw-r--r--    1 ftp      ftp          1024 Dec 15 10:30 f.txt");

        Assert.Equal(2025, entry!.LastModifiedUtc!.Value.Year);
    }

    [Fact]
    public void A_unix_timestamp_with_an_explicit_year_is_taken_literally()
    {
        var entry = Parse("-rw-r--r--    1 ftp      ftp          1024 Aug 28  2019 f.txt");

        Assert.Equal(new DateTimeOffset(2019, 8, 28, 0, 0, 0, TimeSpan.Zero), entry!.LastModifiedUtc);
    }

    [Fact]
    public void A_unix_name_containing_spaces_is_preserved()
    {
        var entry = Parse("-rw-r--r--    1 ftp      ftp          1024 Aug 28 10:30 my file name.txt");

        Assert.Equal("my file name.txt", entry!.Name);
    }

    // ---- DOS / IIS style ---------------------------------------------------

    [Fact]
    public void Parses_a_dos_file_entry()
    {
        var entry = Parse("08-28-26  10:30AM              1024 20260828.txt");

        Assert.Equal("20260828.txt", entry!.Name);
        Assert.Equal(B3RemoteEntryKind.File, entry.Kind);
        Assert.Equal(1024, entry.Length);
        Assert.Equal(new DateTimeOffset(2026, 8, 28, 10, 30, 0, TimeSpan.Zero), entry.LastModifiedUtc);
    }

    [Fact]
    public void Parses_a_dos_directory_entry()
    {
        var entry = Parse("08-28-26  10:30AM       <DIR>          MediaCDI");

        Assert.Equal(B3RemoteEntryKind.Directory, entry!.Kind);
        Assert.Equal("MediaCDI", entry.Name);
        Assert.Null(entry.Length);
    }

    [Fact]
    public void Parses_a_dos_entry_with_a_pm_time()
    {
        var entry = Parse("08-28-26  01:05PM              1024 f.txt");

        Assert.Equal(13, entry!.LastModifiedUtc!.Value.Hour);
    }

    // ---- fallbacks and rejects --------------------------------------------

    [Fact]
    public void A_bare_name_listing_is_treated_as_a_file_of_unknown_size()
    {
        var entry = Parse("20260828.txt");

        Assert.Equal("20260828.txt", entry!.Name);
        Assert.Equal(B3RemoteEntryKind.Unknown, entry.Kind);
        Assert.Null(entry.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("total 48")]
    [InlineData("-rw-r--r--    1 ftp      ftp          1024 Aug 28 10:30 .")]
    [InlineData("drwxr-xr-x    2 ftp      ftp          4096 Aug 28 10:30 ..")]
    public void Noise_and_self_references_are_skipped(string line)
    {
        Assert.Null(Parse(line));
    }

    [Fact]
    public void The_full_path_is_joined_with_forward_slashes_and_no_duplicates()
    {
        Assert.Equal("Public/f.txt", Parse("f.txt", "Public/")!.FullPath);
        Assert.Equal("Public/f.txt", Parse("f.txt", "/Public")!.FullPath);
        Assert.Equal("f.txt", Parse("f.txt", "")!.FullPath);
        Assert.Equal("f.txt", Parse("f.txt", "/")!.FullPath);
    }

    [Fact]
    public void Parsing_a_whole_listing_skips_the_lines_it_cannot_use()
    {
        var listing = string.Join(
            "\r\n",
            "total 3",
            "drwxr-xr-x    2 ftp ftp  4096 Aug 28 10:30 .",
            "drwxr-xr-x    2 ftp ftp  4096 Aug 28 10:30 ..",
            "-rw-r--r--    1 ftp ftp  1024 Aug 28 10:30 a.txt",
            string.Empty,
            "-rw-r--r--    1 ftp ftp  2048 Aug 28 10:31 b.txt");

        var entries = B3FtpListingParser.Parse(listing, "Public");

        Assert.Equal(2, entries.Count);
        Assert.Equal(new[] { "a.txt", "b.txt" }, new[] { entries[0].Name, entries[1].Name });
    }
}
