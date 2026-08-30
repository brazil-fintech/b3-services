using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Transfer;

/// <summary>
/// The transport port: everything the library needs from a remote file server, and nothing more.
/// </summary>
/// <remarks>
/// <para>
/// This is the seam that lets a consumer choose their own transfer stack. The library never references
/// FTP, SFTP or any client library directly; it only calls these four operations. Ship-provided
/// implementations live in the <c>Brazil.FinancialMarket.B3.Files.Transfer.*</c> packages.
/// </para>
/// <para>
/// Implementations are <strong>not</strong> required to be thread-safe: the library obtains one client per
/// operation from an <see cref="IB3FileTransferClientFactory"/> and disposes it afterwards.
/// </para>
/// </remarks>
public interface IB3FileTransferClient : IDisposable
{
    /// <summary>Whether the client currently holds an open session.</summary>
    bool IsConnected { get; }

    /// <summary>Opens a session with the remote server, if one is not already open.</summary>
    /// <exception cref="Exceptions.B3TransferException">The session could not be established.</exception>
    Task ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>Lists the immediate children of a remote directory.</summary>
    /// <param name="remotePath">The directory path, relative to the transport's configured root.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    /// <returns>The entries found; an empty list when the directory exists but is empty.</returns>
    /// <exception cref="Exceptions.B3FileNotFoundException">The directory does not exist.</exception>
    /// <exception cref="Exceptions.B3TransferException">The listing failed.</exception>
    Task<IReadOnlyList<B3RemoteEntry>> ListAsync(string remotePath, CancellationToken cancellationToken = default);

    /// <summary>Checks whether a remote file exists.</summary>
    Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default);

    /// <summary>Opens a readable stream over a remote file.</summary>
    /// <param name="remotePath">The file path, relative to the transport's configured root.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>
    /// A stream the caller owns and must dispose. Implementations may buffer the whole file first when the
    /// underlying protocol does not support holding a data channel open.
    /// </returns>
    /// <exception cref="Exceptions.B3FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="Exceptions.B3TransferException">The download failed.</exception>
    Task<Stream> OpenReadAsync(string remotePath, CancellationToken cancellationToken = default);
}
