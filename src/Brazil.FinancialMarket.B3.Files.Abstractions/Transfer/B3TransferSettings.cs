using System;

namespace Brazil.FinancialMarket.B3.Files.Transfer;

/// <summary>
/// Connection settings shared by the shipped transports, in a shape that binds cleanly from
/// <c>IConfiguration</c>.
/// </summary>
/// <remarks>
/// The defaults point at the B3/CETIP public distribution, which accepts anonymous access. A transport is
/// free to ignore members that do not apply to its protocol.
/// </remarks>
public sealed class B3TransferSettings
{
    /// <summary>The default host for the B3/CETIP public file distribution.</summary>
    public const string DefaultHost = "ftp-t.cetip.com.br";

    /// <summary>The default root directory holding the public files.</summary>
    public const string DefaultRootPath = "/Public";

    /// <summary>The remote host name. Defaults to <see cref="DefaultHost"/>.</summary>
    public string Host { get; set; } = DefaultHost;

    /// <summary>The remote port. <c>0</c> (the default) lets the transport choose its protocol default.</summary>
    public int Port { get; set; }

    /// <summary>The user name. Defaults to <c>anonymous</c>, which is what the public distribution expects.</summary>
    public string UserName { get; set; } = "anonymous";

    /// <summary>The password. Anonymous FTP conventionally takes an e-mail address here.</summary>
    public string? Password { get; set; } = "anonymous@";

    /// <summary>
    /// The directory every relative remote path is resolved against. Defaults to <see cref="DefaultRootPath"/>.
    /// </summary>
    public string RootPath { get; set; } = DefaultRootPath;

    /// <summary>How long to wait for a session to be established. Defaults to 30 seconds.</summary>
    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a single transfer may take before it is abandoned. Defaults to 5 minutes.</summary>
    public TimeSpan OperationTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Whether to use passive mode. Ignored by protocols that have no such concept. Defaults to <see langword="true"/>.</summary>
    public bool UsePassiveMode { get; set; } = true;

    /// <summary>Whether to negotiate transport-level encryption when the protocol supports it.</summary>
    public bool UseSsl { get; set; }

    /// <summary>
    /// A private key file used instead of, or in addition to, <see cref="Password"/>. SFTP only.
    /// </summary>
    public string? PrivateKeyPath { get; set; }

    /// <summary>The passphrase protecting <see cref="PrivateKeyPath"/>, when it is encrypted.</summary>
    public string? PrivateKeyPassphrase { get; set; }

    /// <summary>
    /// Expected host key fingerprints, base64 SHA-256 as printed by <c>ssh-keyscan</c>. When non-empty, an
    /// SFTP transport must reject a server whose key is not listed. SFTP only.
    /// </summary>
    public string[] TrustedHostKeyFingerprints { get; set; } = Array.Empty<string>();

    /// <summary>Throws when the settings cannot produce a usable connection.</summary>
    /// <exception cref="ArgumentException">A required value is missing.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            throw new ArgumentException($"{nameof(Host)} must not be blank.", nameof(Host));
        }

        if (Port < 0 || Port > 65535)
        {
            throw new ArgumentException($"{nameof(Port)} must be between 0 and 65535.", nameof(Port));
        }

        if (ConnectTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentException($"{nameof(ConnectTimeout)} must be positive.", nameof(ConnectTimeout));
        }

        if (OperationTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentException($"{nameof(OperationTimeout)} must be positive.", nameof(OperationTimeout));
        }
    }
}
