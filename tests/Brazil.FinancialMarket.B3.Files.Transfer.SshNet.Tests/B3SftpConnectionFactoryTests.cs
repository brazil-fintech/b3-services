using System;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Brazil.FinancialMarket.B3.Files.Transfer.SshNet;
using Renci.SshNet;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet.Tests;

public sealed class B3SftpConnectionFactoryTests
{
    private static B3TransferSettings Settings() => new B3TransferSettings
    {
        Host = "sftp.example.com",
        UserName = "b3-reader",
        Password = "s3cret",
        Port = 0,
    };

    [Fact]
    public void Password_settings_produce_a_password_authentication_method()
    {
        var info = B3SftpConnectionFactory.Create(Settings());

        Assert.Equal("sftp.example.com", info.Host);
        Assert.Equal("b3-reader", info.Username);
        Assert.Single(info.AuthenticationMethods.OfType<PasswordAuthenticationMethod>());
    }

    [Fact]
    public void An_unset_port_falls_back_to_22_rather_than_the_ftp_default()
    {
        Assert.Equal(22, B3SftpConnectionFactory.Create(Settings()).Port);
        Assert.Equal(22, B3SftpConnectionFactory.DefaultSftpPort);
    }

    [Fact]
    public void An_explicit_port_is_honoured()
    {
        var settings = Settings();
        settings.Port = 2222;

        Assert.Equal(2222, B3SftpConnectionFactory.Create(settings).Port);
    }

    [Fact]
    public void The_connect_timeout_is_carried_onto_the_connection()
    {
        var settings = Settings();
        settings.ConnectTimeout = TimeSpan.FromSeconds(7);

        Assert.Equal(TimeSpan.FromSeconds(7), B3SftpConnectionFactory.Create(settings).Timeout);
    }

    [Fact]
    public void A_missing_user_name_is_rejected()
    {
        var settings = Settings();
        settings.UserName = "  ";

        Assert.Throws<ArgumentException>(() => B3SftpConnectionFactory.Create(settings));
    }

    [Fact]
    public void Having_neither_a_password_nor_a_key_is_rejected()
    {
        var settings = Settings();
        settings.Password = null;

        var ex = Assert.Throws<ArgumentException>(() => B3SftpConnectionFactory.Create(settings));
        Assert.Contains("PrivateKeyPath", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unreadable_private_key_is_reported_as_a_configuration_error()
    {
        var settings = Settings();
        settings.PrivateKeyPath = "/does/not/exist/id_ed25519";

        var ex = Assert.Throws<B3TransferException>(() => B3SftpConnectionFactory.Create(settings));
        Assert.Contains("/does/not/exist/id_ed25519", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Invalid_settings_are_rejected_before_anything_else()
    {
        Assert.Throws<ArgumentNullException>(() => B3SftpConnectionFactory.Create(null!));
        Assert.Throws<ArgumentException>(
            () => B3SftpConnectionFactory.Create(new B3TransferSettings { Host = " ", UserName = "u", Password = "p" }));
    }
}
