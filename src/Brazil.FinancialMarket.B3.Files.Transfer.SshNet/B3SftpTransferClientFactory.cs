using System;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Transfer;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

/// <summary>Creates <see cref="B3SftpTransferClient"/> instances from a single set of settings.</summary>
public sealed class B3SftpTransferClientFactory : IB3FileTransferClientFactory
{
    private readonly B3TransferSettings _settings;
    private readonly IB3Observability _observability;

    /// <summary>Initialises a factory.</summary>
    /// <param name="settings">
    /// The connection settings. They are validated eagerly, and a configured private key is read once here,
    /// so a misconfiguration fails at startup rather than on the first scheduled run.
    /// </param>
    /// <param name="observability">The observability stack, or null to discard telemetry.</param>
    public B3SftpTransferClientFactory(B3TransferSettings settings, IB3Observability? observability = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _observability = observability ?? NullObservability.Instance;

        // Building the connection info now surfaces a bad key path, a missing credential or an invalid
        // host while the process is still starting up.
        B3SftpConnectionFactory.Create(_settings);
    }

    /// <inheritdoc />
    public IB3FileTransferClient Create() => new B3SftpTransferClient(_settings, _observability.Logger);
}
