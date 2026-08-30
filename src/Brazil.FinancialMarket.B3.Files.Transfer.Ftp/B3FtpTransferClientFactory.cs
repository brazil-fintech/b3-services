using System;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Transfer;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

/// <summary>Creates <see cref="B3FtpTransferClient"/> instances from a single set of settings.</summary>
public sealed class B3FtpTransferClientFactory : IB3FileTransferClientFactory
{
    private readonly B3TransferSettings _settings;
    private readonly IB3Observability _observability;

    /// <summary>Initialises a factory.</summary>
    /// <param name="settings">The connection settings, validated eagerly so a misconfiguration fails at startup.</param>
    /// <param name="observability">The observability stack, or null to discard telemetry.</param>
    public B3FtpTransferClientFactory(B3TransferSettings settings, IB3Observability? observability = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Validate();
        _observability = observability ?? NullObservability.Instance;
    }

    /// <inheritdoc />
    public IB3FileTransferClient Create() => new B3FtpTransferClient(_settings, _observability.Logger);
}
