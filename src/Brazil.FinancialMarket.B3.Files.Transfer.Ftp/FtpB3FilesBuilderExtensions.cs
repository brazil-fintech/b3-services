using System;
using Brazil.FinancialMarket.B3.Files.DependencyInjection;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Microsoft.Extensions.DependencyInjection;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

/// <summary>Wires the FTP transport into the B3 files client.</summary>
public static class FtpB3FilesBuilderExtensions
{
    /// <summary>
    /// Uses FTP as the transport, defaulting to anonymous access to the B3/CETIP public distribution.
    /// </summary>
    /// <param name="builder">The builder returned by <c>AddB3Files</c>.</param>
    /// <param name="configure">Adjusts the connection settings. Defaults target <c>ftp-t.cetip.com.br/Public</c>.</param>
    /// <example>
    /// <code>
    /// services.AddB3Files()
    ///         .UseFtp()                       // ftp-t.cetip.com.br, anonymous, /Public
    ///         .UseSerilog();
    /// </code>
    /// </example>
    public static B3FilesBuilder UseFtp(this B3FilesBuilder builder, Action<B3TransferSettings>? configure = null)
    {
        if (builder is null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        var settings = new B3TransferSettings();
        configure?.Invoke(settings);
        settings.Validate();

        // Resolved lazily so the factory picks up whichever observability the host registered, regardless
        // of the order the Use... calls were made in.
        builder.Services.AddSingleton<IB3FileTransferClientFactory>(provider =>
            new B3FtpTransferClientFactory(
                settings,
                provider.GetService<IB3Observability>() ?? NullObservability.Instance));

        return builder;
    }

    /// <summary>Uses FTP as the transport with pre-built settings.</summary>
    public static B3FilesBuilder UseFtp(this B3FilesBuilder builder, B3TransferSettings settings)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        return builder.UseFtp(target => Copy(settings, target));
    }

    private static void Copy(B3TransferSettings source, B3TransferSettings target)
    {
        target.Host = source.Host;
        target.Port = source.Port;
        target.UserName = source.UserName;
        target.Password = source.Password;
        target.RootPath = source.RootPath;
        target.ConnectTimeout = source.ConnectTimeout;
        target.OperationTimeout = source.OperationTimeout;
        target.UsePassiveMode = source.UsePassiveMode;
        target.UseSsl = source.UseSsl;
        target.PrivateKeyPath = source.PrivateKeyPath;
        target.PrivateKeyPassphrase = source.PrivateKeyPassphrase;
        target.TrustedHostKeyFingerprints = source.TrustedHostKeyFingerprints;
    }
}
