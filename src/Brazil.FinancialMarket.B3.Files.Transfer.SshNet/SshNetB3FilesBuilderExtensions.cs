using System;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Microsoft.Extensions.DependencyInjection;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

/// <summary>Wires the SSH.NET SFTP transport into the B3 files client.</summary>
public static class SshNetB3FilesBuilderExtensions
{
    /// <summary>
    /// Uses SFTP (over SSH.NET) as the transport.
    /// </summary>
    /// <param name="builder">The builder returned by <c>AddB3Files</c>.</param>
    /// <param name="configure">
    /// Configures the connection. A user name and either a password or a private key are required; pin
    /// <see cref="B3TransferSettings.TrustedHostKeyFingerprints"/> to reject an unexpected host key.
    /// </param>
    /// <example>
    /// <code>
    /// services.AddB3Files()
    ///         .UseSftp(settings =>
    ///         {
    ///             settings.Host = "sftp.partner.example";
    ///             settings.UserName = "b3-reader";
    ///             settings.PrivateKeyPath = "/etc/secrets/b3_ed25519";
    ///             settings.RootPath = "/Public";
    ///             settings.TrustedHostKeyFingerprints = new[] { "SHA256:abc123..." };
    ///         });
    /// </code>
    /// </example>
    public static B3FilesBuilder UseSftp(this B3FilesBuilder builder, Action<B3TransferSettings> configure)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (configure is null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        var settings = new B3TransferSettings
        {
            // The FTP defaults do not carry over: SFTP has its own port and no anonymous convention.
            Host = string.Empty,
            Port = B3SftpConnectionFactory.DefaultSftpPort,
            UserName = string.Empty,
            Password = null,
        };

        configure(settings);
        settings.Validate();

        // Build the connection info now, not on first use: a missing credential, an unreadable private key
        // or a bad host must fail while the process is starting, not at 03:00 on the first scheduled run.
        B3SftpConnectionFactory.Create(settings);

        builder.Services.AddSingleton<IB3FileTransferClientFactory>(provider =>
            new B3SftpTransferClientFactory(
                settings,
                provider.GetService<IB3Observability>() ?? NullObservability.Instance));

        return builder;
    }
}
