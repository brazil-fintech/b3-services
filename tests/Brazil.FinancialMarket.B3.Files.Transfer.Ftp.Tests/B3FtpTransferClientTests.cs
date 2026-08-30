using System;
using System.Net;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp.Tests;

public sealed class B3FtpTransferClientTests
{
    private static B3TransferSettings Settings() => new B3TransferSettings
    {
        Host = "ftp-t.cetip.com.br",
        RootPath = "/Public",
    };

    [Fact]
    public void The_defaults_target_the_b3_public_distribution_anonymously()
    {
        var settings = new B3TransferSettings();

        Assert.Equal("ftp-t.cetip.com.br", settings.Host);
        Assert.Equal("/Public", settings.RootPath);
        Assert.Equal("anonymous", settings.UserName);
        Assert.True(settings.UsePassiveMode);
    }

    [Fact]
    public void Construction_validates_the_settings_eagerly()
    {
        Assert.Throws<ArgumentException>(() => new B3FtpTransferClient(new B3TransferSettings { Host = " " }));
        Assert.Throws<ArgumentException>(() => new B3FtpTransferClient(new B3TransferSettings { Port = 70000 }));
        Assert.Throws<ArgumentNullException>(() => new B3FtpTransferClient(null!));
    }

    [Fact]
    public void A_new_client_is_not_yet_connected()
    {
        using var client = new B3FtpTransferClient(Settings());

        Assert.False(client.IsConnected);
    }

    [Fact]
    public async Task Operations_after_disposal_are_rejected()
    {
        var client = new B3FtpTransferClient(Settings());
        client.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ConnectAsync());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ListAsync("MediaCDI"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ExistsAsync("f.txt"));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => client.OpenReadAsync("f.txt"));
    }

    [Fact]
    public void Disposing_twice_is_harmless()
    {
        var client = new B3FtpTransferClient(Settings());

        client.Dispose();
        client.Dispose();
    }

    // ---- error translation -------------------------------------------------
    // The status-code mapping is the part of the transport that decides whether the retry policy will
    // spin, so it is worth pinning down without a live server.

    [Fact]
    public void A_550_status_becomes_a_not_found_error_so_it_is_not_retried()
    {
        var translated = B3FtpTransferClient.TranslateStatus(
            FtpStatusCode.ActionNotTakenFileUnavailable, "550 No such file", "MediaCDI/20260828.txt", null);

        var notFound = Assert.IsType<B3FileNotFoundException>(translated);
        Assert.Equal("MediaCDI/20260828.txt", notFound.RemotePath);
    }

    [Fact]
    public void A_busy_file_status_is_also_treated_as_not_found()
    {
        Assert.IsType<B3FileNotFoundException>(B3FtpTransferClient.TranslateStatus(
            FtpStatusCode.ActionNotTakenFileUnavailableOrBusy, null, "f.txt", null));
    }

    [Theory]
    [InlineData(FtpStatusCode.NotLoggedIn)]
    [InlineData(FtpStatusCode.AccountNeeded)]
    public void A_login_failure_is_reported_as_a_credentials_problem(FtpStatusCode status)
    {
        var translated = B3FtpTransferClient.TranslateStatus(status, null, "f.txt", null);

        Assert.IsType<B3TransferException>(translated);
        Assert.Contains("credentials", translated.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Any_other_status_becomes_a_generic_transfer_error_that_can_be_retried()
    {
        var translated = B3FtpTransferClient.TranslateStatus(
            FtpStatusCode.ServiceNotAvailable, "421 Too many connections", "f.txt", null);

        Assert.IsType<B3TransferException>(translated);
        Assert.Equal("f.txt", translated.RemotePath);
        Assert.Contains("421 Too many connections", translated.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_inner_exception_is_preserved_for_diagnosis()
    {
        var cause = new WebException("boom");

        Assert.Same(
            cause,
            B3FtpTransferClient.TranslateStatus(FtpStatusCode.ServiceNotAvailable, null, "f.txt", cause).InnerException);
    }

    [Fact]
    public void A_transport_level_failure_with_no_ftp_response_still_translates()
    {
        var translated = B3FtpTransferClient.Translate(
            new WebException("host unreachable", WebExceptionStatus.NameResolutionFailure),
            "f.txt");

        Assert.IsType<B3TransferException>(translated);
        Assert.Contains("host unreachable", translated.Message, StringComparison.Ordinal);
    }
}
