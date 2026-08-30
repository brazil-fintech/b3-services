namespace Brazil.FinancialMarket.B3.Files.Transfer;

/// <summary>
/// Creates transfer clients on demand.
/// </summary>
/// <remarks>
/// The library resolves a factory rather than a client so that a singleton service can still perform
/// concurrent transfers: each operation gets its own short-lived, single-threaded session. It also keeps
/// connection lifetime out of the DI container, where a long-lived FTP socket would go stale.
/// </remarks>
public interface IB3FileTransferClientFactory
{
    /// <summary>Creates a new, not-yet-connected client. The caller owns and disposes it.</summary>
    IB3FileTransferClient Create();
}
