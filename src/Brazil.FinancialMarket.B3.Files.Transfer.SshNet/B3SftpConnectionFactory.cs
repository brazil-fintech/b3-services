using System;
using System.Collections.Generic;
using System.IO;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Renci.SshNet;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

/// <summary>Builds an SSH.NET <see cref="ConnectionInfo"/> from the library's transfer settings.</summary>
/// <remarks>
/// Isolated from the client so that the authentication choice — key, password, or both — is a pure function
/// of configuration and can be asserted on without opening a socket.
/// </remarks>
public static class B3SftpConnectionFactory
{
    /// <summary>The port used when the settings leave <see cref="B3TransferSettings.Port"/> unset.</summary>
    public const int DefaultSftpPort = 22;

    /// <summary>Builds the connection info.</summary>
    /// <param name="settings">The connection settings.</param>
    /// <exception cref="ArgumentException">The settings cannot produce a usable connection.</exception>
    /// <exception cref="B3TransferException">A configured private key could not be read.</exception>
    public static ConnectionInfo Create(B3TransferSettings settings)
    {
        if (settings is null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        settings.Validate();

        if (string.IsNullOrWhiteSpace(settings.UserName))
        {
            throw new ArgumentException("SFTP requires a user name.", nameof(settings));
        }

        var methods = new List<AuthenticationMethod>();

        if (!string.IsNullOrWhiteSpace(settings.PrivateKeyPath))
        {
            methods.Add(new PrivateKeyAuthenticationMethod(settings.UserName, LoadPrivateKey(settings)));
        }

        if (!string.IsNullOrEmpty(settings.Password))
        {
            methods.Add(new PasswordAuthenticationMethod(settings.UserName, settings.Password));
        }

        if (methods.Count == 0)
        {
            throw new ArgumentException(
                $"SFTP requires either {nameof(B3TransferSettings.Password)} or {nameof(B3TransferSettings.PrivateKeyPath)}.",
                nameof(settings));
        }

        var connectionInfo = new ConnectionInfo(
            settings.Host,
            settings.Port > 0 ? settings.Port : DefaultSftpPort,
            settings.UserName,
            methods.ToArray())
        {
            Timeout = settings.ConnectTimeout,
        };

        return connectionInfo;
    }

    private static PrivateKeyFile LoadPrivateKey(B3TransferSettings settings)
    {
        try
        {
            return string.IsNullOrEmpty(settings.PrivateKeyPassphrase)
                ? new PrivateKeyFile(settings.PrivateKeyPath!)
                : new PrivateKeyFile(settings.PrivateKeyPath!, settings.PrivateKeyPassphrase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            // A bad key path or passphrase is a configuration error, and saying so beats an SSH.NET
            // exception surfacing from deep inside a connect attempt.
            throw new B3TransferException(
                $"The private key at '{settings.PrivateKeyPath}' could not be read: {ex.Message}",
                ex);
        }
    }
}
