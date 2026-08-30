using System;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Brazil.FinancialMarket.B3.Files.Transfer.Ftp;
using Microsoft.Extensions.DependencyInjection;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp.Tests;

public sealed class FtpB3FilesBuilderExtensionsTests
{
    [Fact]
    public void UseFtp_satisfies_the_transport_the_client_requires()
    {
        var provider = new ServiceCollection().AddB3Files().UseFtp().Services.BuildServiceProvider();

        Assert.IsType<B3FtpTransferClientFactory>(provider.GetRequiredService<IB3FileTransferClientFactory>());
        Assert.NotNull(provider.GetRequiredService<IB3FilesClient>());
    }

    [Fact]
    public void The_factory_produces_a_fresh_client_per_call()
    {
        var factory = new ServiceCollection()
            .AddB3Files()
            .UseFtp()
            .Services
            .BuildServiceProvider()
            .GetRequiredService<IB3FileTransferClientFactory>();

        using var first = factory.Create();
        using var second = factory.Create();

        Assert.NotSame(first, second);
    }

    [Fact]
    public void Settings_can_be_configured_inline()
    {
        var provider = new ServiceCollection()
            .AddB3Files()
            .UseFtp(settings =>
            {
                settings.Host = "ftp.example.com";
                settings.Port = 2121;
                settings.UseSsl = true;
            })
            .Services
            .BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<IB3FileTransferClientFactory>().Create());
    }

    [Fact]
    public void Invalid_settings_fail_at_registration_rather_than_at_first_use()
    {
        Assert.Throws<ArgumentException>(
            () => new ServiceCollection().AddB3Files().UseFtp(settings => settings.Host = string.Empty));
    }

    [Fact]
    public void Pre_built_settings_are_copied_rather_than_captured()
    {
        var settings = new B3TransferSettings { Host = "ftp.example.com" };

        var builder = new ServiceCollection().AddB3Files().UseFtp(settings);
        settings.Host = string.Empty; // mutating afterwards must not corrupt the registration

        Assert.NotNull(builder.Services.BuildServiceProvider().GetRequiredService<IB3FileTransferClientFactory>().Create());
    }

    [Fact]
    public void UseFtp_rejects_null_arguments()
    {
        Assert.Throws<ArgumentNullException>(() => ((B3FilesBuilder)null!).UseFtp());
        Assert.Throws<ArgumentNullException>(
            () => new ServiceCollection().AddB3Files().UseFtp((B3TransferSettings)null!));
    }

    [Fact]
    public void The_factory_validates_its_settings_eagerly()
    {
        Assert.Throws<ArgumentException>(
            () => new B3FtpTransferClientFactory(new B3TransferSettings { ConnectTimeout = TimeSpan.Zero }));
        Assert.Throws<ArgumentNullException>(() => new B3FtpTransferClientFactory(null!));
    }
}
