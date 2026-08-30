using System;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Brazil.FinancialMarket.B3.Files.Transfer.SshNet;
using Microsoft.Extensions.DependencyInjection;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet.Tests;

public sealed class SshNetB3FilesBuilderExtensionsTests
{
    private static IServiceProvider Wire(Action<B3TransferSettings> configure) =>
        new ServiceCollection().AddB3Files().UseSftp(configure).Services.BuildServiceProvider();

    [Fact]
    public void UseSftp_satisfies_the_transport_the_client_requires()
    {
        var provider = Wire(settings =>
        {
            settings.Host = "sftp.example.com";
            settings.UserName = "b3-reader";
            settings.Password = "s3cret";
        });

        Assert.IsType<B3SftpTransferClientFactory>(provider.GetRequiredService<IB3FileTransferClientFactory>());
        Assert.NotNull(provider.GetRequiredService<IB3FilesClient>());
    }

    [Fact]
    public void The_ftp_anonymous_defaults_do_not_leak_into_sftp()
    {
        // Silently connecting to the FTP host as "anonymous" would be a surprising default for SFTP.
        var ex = Assert.Throws<ArgumentException>(() => Wire(_ => { }));

        Assert.Contains("Host", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Credentials_are_required()
    {
        Assert.Throws<ArgumentException>(() => Wire(settings =>
        {
            settings.Host = "sftp.example.com";
            settings.UserName = "b3-reader";
        }));
    }

    [Fact]
    public void The_factory_produces_a_fresh_client_per_call()
    {
        var factory = Wire(settings =>
        {
            settings.Host = "sftp.example.com";
            settings.UserName = "b3-reader";
            settings.Password = "s3cret";
        }).GetRequiredService<IB3FileTransferClientFactory>();

        using var first = factory.Create();
        using var second = factory.Create();

        Assert.NotSame(first, second);
    }

    [Fact]
    public void Host_key_pinning_can_be_configured()
    {
        var provider = Wire(settings =>
        {
            settings.Host = "sftp.example.com";
            settings.UserName = "b3-reader";
            settings.Password = "s3cret";
            settings.TrustedHostKeyFingerprints = new[] { "SHA256:n3xVHDPn0zM7Yk6cU9nVN3fRXqUcvJ9wZ4uH1sVtQ2A=" };
        });

        using var client = provider.GetRequiredService<IB3FileTransferClientFactory>().Create();

        Assert.IsType<B3SftpTransferClient>(client);
    }

    [Fact]
    public void UseSftp_rejects_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => ((B3FilesBuilder)null!).UseSftp(_ => { }));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddB3Files().UseSftp(null!));
    }

    [Fact]
    public void The_factory_validates_its_settings_eagerly()
    {
        Assert.Throws<ArgumentNullException>(() => new B3SftpTransferClientFactory(null!));
        Assert.Throws<ArgumentException>(
            () => new B3SftpTransferClientFactory(new B3TransferSettings { Host = "h", UserName = "u", Password = null }));
    }
}
