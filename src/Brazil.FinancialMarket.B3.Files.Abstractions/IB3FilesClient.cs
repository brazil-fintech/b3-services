using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files;

/// <summary>
/// The entry point consumers depend on: read a published B3/CETIP dataset as typed records.
/// </summary>
/// <remarks>
/// <para>
/// Implementations are thread-safe and intended to be registered as a singleton. Each call acquires its own
/// transfer session, so concurrent reads do not contend.
/// </para>
/// <para>
/// The interface is what APIs, workers and downstream libraries take a dependency on; every other type in
/// this library is either a value passed across it or a seam behind it.
/// </para>
/// </remarks>
public interface IB3FilesClient
{
    /// <summary>Downloads and parses a dataset for a reference date, materialising every record.</summary>
    /// <typeparam name="TRecord">The record type.</typeparam>
    /// <param name="dataset">The dataset key.</param>
    /// <param name="date">The reference date.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Exceptions.B3DatasetNotRegisteredException">The dataset is not in the catalog.</exception>
    /// <exception cref="Exceptions.B3FileNotFoundException">The file has not been published for that date.</exception>
    /// <exception cref="Exceptions.B3TransferException">The download failed.</exception>
    /// <exception cref="Exceptions.B3ParseException">The file did not match the expected layout.</exception>
    Task<B3DatasetResult<TRecord>> GetAsync<TRecord>(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads and parses a dataset, yielding records as they are read instead of buffering them.
    /// </summary>
    /// <remarks>Prefer this over <see cref="GetAsync{TRecord}"/> for the large daily position files.</remarks>
    /// <typeparam name="TRecord">The record type.</typeparam>
    /// <param name="dataset">The dataset key.</param>
    /// <param name="date">The reference date.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    IAsyncEnumerable<TRecord> StreamAsync<TRecord>(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        CancellationToken cancellationToken = default);

    /// <summary>Whether the file backing a dataset has been published for a reference date.</summary>
    Task<bool> ExistsAsync<TRecord>(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        CancellationToken cancellationToken = default);

    /// <summary>Lists the immediate children of a remote directory, for discovery and diagnostics.</summary>
    /// <param name="remotePath">The directory path, relative to the transport's configured root.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<IReadOnlyList<B3RemoteEntry>> ListAsync(string remotePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the raw bytes of a remote file, bypassing the catalog and parsing.
    /// </summary>
    /// <remarks>
    /// The escape hatch for a file this library has no parser for yet. The caller owns and disposes the
    /// returned stream.
    /// </remarks>
    /// <param name="remotePath">The file path, relative to the transport's configured root.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    Task<Stream> OpenRawAsync(string remotePath, CancellationToken cancellationToken = default);
}
