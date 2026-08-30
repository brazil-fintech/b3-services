using System;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Brazil.FinancialMarket.B3.Files.Transfer.SshNet;
using Renci.SshNet.Common;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet.Tests;

public sealed class B3SftpPathTests
{
    [Theory]
    [InlineData("Public", "MediaCDI/f.txt", "Public/MediaCDI/f.txt")]
    [InlineData("/Public/", "/f.txt", "Public/f.txt")]
    [InlineData("", "f.txt", "f.txt")]
    [InlineData("Public", "", "Public")]
    [InlineData(null, null, "")]
    [InlineData(@"Public\sub", @"a\b.txt", "Public/sub/a/b.txt")]
    public void Combine_joins_with_exactly_one_separator(string? left, string? right, string expected)
    {
        Assert.Equal(expected, B3SftpPath.Combine(left, right));
    }
}

public sealed class B3SftpEntryMappingTests
{
    private static readonly DateTime Modified = new DateTime(2026, 8, 28, 10, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void A_regular_file_keeps_its_size_and_timestamp()
    {
        var entry = B3SftpTransferClient.MapEntry("20260828.txt", "Public/20260828.txt", false, false, 1024, Modified);

        Assert.NotNull(entry);
        Assert.Equal(B3RemoteEntryKind.File, entry!.Kind);
        Assert.Equal(1024, entry.Length);
        Assert.Equal(new DateTimeOffset(Modified), entry.LastModifiedUtc);
        Assert.Equal("Public/20260828.txt", entry.FullPath);
    }

    [Fact]
    public void A_directory_is_reported_without_a_size()
    {
        var entry = B3SftpTransferClient.MapEntry("MediaCDI", "Public/MediaCDI", true, false, 4096, Modified);

        Assert.Equal(B3RemoteEntryKind.Directory, entry!.Kind);
        Assert.Null(entry.Length);
    }

    [Fact]
    public void A_symbolic_link_wins_over_the_directory_flag()
    {
        // SFTP reports a link to a directory as both; the entry is the link, not its target.
        var entry = B3SftpTransferClient.MapEntry("latest", "Public/latest", true, true, 0, Modified);

        Assert.Equal(B3RemoteEntryKind.SymbolicLink, entry!.Kind);
    }

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("")]
    [InlineData("   ")]
    public void Self_references_and_blanks_are_skipped(string name)
    {
        Assert.Null(B3SftpTransferClient.MapEntry(name, "Public/" + name, true, false, 0, Modified));
    }

    [Fact]
    public void A_default_timestamp_is_reported_as_unknown_rather_than_year_one()
    {
        var entry = B3SftpTransferClient.MapEntry("f.txt", "Public/f.txt", false, false, 10, default);

        Assert.Null(entry!.LastModifiedUtc);
    }
}

public sealed class B3SftpErrorTranslationTests
{
    [Fact]
    public void A_missing_path_becomes_a_not_found_error_so_it_is_not_retried()
    {
        var translated = B3SftpTransferClient.Translate(
            new SftpPathNotFoundException("no such file"), "MediaCDI/20260828.txt");

        var notFound = Assert.IsType<B3FileNotFoundException>(translated);
        Assert.Equal("MediaCDI/20260828.txt", notFound.RemotePath);
    }

    [Fact]
    public void Permission_denied_becomes_a_retryable_transfer_error()
    {
        var translated = B3SftpTransferClient.Translate(new SftpPermissionDeniedException("denied"), "f.txt");

        Assert.IsType<B3TransferException>(translated);
        Assert.IsNotType<B3FileNotFoundException>(translated);
    }

    [Fact]
    public void An_authentication_failure_is_reported_as_a_credentials_problem()
    {
        var translated = B3SftpTransferClient.Translate(new SshAuthenticationException("bad key"), "f.txt");

        Assert.Contains("credentials", translated.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_timeout_is_reported_as_such()
    {
        var translated = B3SftpTransferClient.Translate(new SshOperationTimeoutException("slow"), "f.txt");

        Assert.Contains("timed out", translated.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_connection_failure_is_translated()
    {
        Assert.IsType<B3TransferException>(
            B3SftpTransferClient.Translate(new SshConnectionException("reset"), "f.txt"));
    }

    [Fact]
    public void A_generic_ssh_failure_is_translated()
    {
        Assert.IsType<B3TransferException>(B3SftpTransferClient.Translate(new SshException("odd"), "f.txt"));
    }

    [Fact]
    public void A_failure_that_is_not_ssh_related_is_left_alone()
    {
        var cause = new InvalidOperationException("not our business");

        Assert.Same(cause, B3SftpTransferClient.Translate(cause, "f.txt"));
    }

    [Fact]
    public void The_cause_is_preserved_for_diagnosis()
    {
        var cause = new SftpPathNotFoundException("no such file");

        Assert.Same(cause, B3SftpTransferClient.Translate(cause, "f.txt").InnerException);
    }
}

public sealed class B3SftpTransferClientLifetimeTests
{
    private static B3TransferSettings Settings() => new B3TransferSettings
    {
        Host = "sftp.example.com",
        UserName = "b3-reader",
        Password = "s3cret",
    };

    [Fact]
    public async Task Operations_after_disposal_are_rejected()
    {
        var client = new B3SftpTransferClient(Settings());
        client.Dispose();

        Assert.False(client.IsConnected);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ConnectAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ListAsync("MediaCDI"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ExistsAsync("f.txt"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.OpenReadAsync("f.txt"));
    }

    [Fact]
    public void Disposing_twice_is_harmless()
    {
        var client = new B3SftpTransferClient(Settings());

        client.Dispose();
        client.Dispose();
    }

    [Fact]
    public void Construction_rejects_missing_settings()
    {
        Assert.Throws<ArgumentNullException>(() => new B3SftpTransferClient(null!));
    }

    [Fact]
    public void A_client_that_cannot_be_configured_fails_at_construction()
    {
        var settings = Settings();
        settings.Password = null;

        Assert.Throws<ArgumentException>(() => new B3SftpTransferClient(settings));
    }
}
