using System;
using System.Collections;
using System.Collections.Generic;

namespace Brazil.FinancialMarket.B3.Files.Domain;

/// <summary>
/// The materialised contents of one published file, together with the provenance a caller needs to audit
/// or cache it.
/// </summary>
/// <typeparam name="TRecord">The record type.</typeparam>
public sealed class B3DatasetResult<TRecord> : IReadOnlyList<TRecord>
{
    private readonly IReadOnlyList<TRecord> _records;

    /// <summary>Initialises a new result.</summary>
    /// <param name="dataset">The dataset that was read.</param>
    /// <param name="date">The reference date the file was requested for.</param>
    /// <param name="remotePath">The remote path the content came from.</param>
    /// <param name="records">The parsed records, in file order.</param>
    /// <param name="retrievedAtUtc">When the download completed.</param>
    public B3DatasetResult(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        string remotePath,
        IReadOnlyList<TRecord> records,
        DateTimeOffset retrievedAtUtc)
    {
        Dataset = dataset ?? throw new ArgumentNullException(nameof(dataset));
        Date = date;
        RemotePath = remotePath ?? throw new ArgumentNullException(nameof(remotePath));
        _records = records ?? throw new ArgumentNullException(nameof(records));
        RetrievedAtUtc = retrievedAtUtc;
    }

    /// <summary>The dataset that was read.</summary>
    public B3Dataset<TRecord> Dataset { get; }

    /// <summary>The reference date the file was requested for.</summary>
    public TradeDate Date { get; }

    /// <summary>The remote path the content came from.</summary>
    public string RemotePath { get; }

    /// <summary>When the download completed.</summary>
    public DateTimeOffset RetrievedAtUtc { get; }

    /// <summary>The parsed records, in file order.</summary>
    public IReadOnlyList<TRecord> Records => _records;

    /// <inheritdoc />
    public int Count => _records.Count;

    /// <inheritdoc />
    public TRecord this[int index] => _records[index];

    /// <summary>
    /// The single record in the file.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file did not contain exactly one record.</exception>
    /// <remarks>
    /// Several B3/CETIP files hold one value for the day (the average DI rate, the DI index). This gives
    /// those callers a direct accessor instead of an indexer plus a length check.
    /// </remarks>
    public TRecord Single()
    {
        if (_records.Count != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly one record in '{RemotePath}' for dataset '{Dataset.Name}' but found {_records.Count}.");
        }

        return _records[0];
    }

    /// <summary>The single record in the file, or the type default when the file was empty.</summary>
    /// <exception cref="InvalidOperationException">The file contained more than one record.</exception>
    public TRecord? SingleOrDefault()
    {
        if (_records.Count == 0)
        {
            return default;
        }

        return Single();
    }

    /// <inheritdoc />
    public IEnumerator<TRecord> GetEnumerator() => _records.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc />
    public override string ToString() => $"{Dataset.Name} @ {Date}: {Count} record(s) from {RemotePath}";
}
