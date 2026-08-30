using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Catalog;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Resilience;
using Brazil.FinancialMarket.B3.Files.Time;
using Brazil.FinancialMarket.B3.Files.Transfer;

namespace Brazil.FinancialMarket.B3.Files.Client;

/// <summary>
/// The default <see cref="IB3FilesClient"/>: resolves a dataset through the catalog, fetches it through the
/// configured transport under the configured retry policy, and parses it with the dataset's parser.
/// </summary>
/// <remarks>
/// <para>
/// This class is the application layer. It owns the <em>sequence</em> of a read and nothing else — it does
/// not know FTP from SFTP, Serilog from OpenTelemetry, or one file layout from another. Every one of those
/// is behind a port it was handed.
/// </para>
/// <para>
/// It is thread-safe and meant to be a singleton: no mutable state is kept between calls, and each call
/// takes its own transfer client from the factory.
/// </para>
/// </remarks>
public sealed class B3FilesClient : IB3FilesClient
{
    private const string DatasetActivityName = "B3.Files.GetDataset";
    private const string ListActivityName = "B3.Files.List";
    private const string OpenRawActivityName = "B3.Files.OpenRaw";

    private readonly IB3FileTransferClientFactory _transferClientFactory;
    private readonly IB3FileCatalog _catalog;
    private readonly IB3Observability _observability;
    private readonly IB3RetryPolicy _retryPolicy;
    private readonly IB3Clock _clock;

    /// <summary>Initialises a client.</summary>
    /// <param name="transferClientFactory">Creates the per-operation transfer sessions.</param>
    /// <param name="catalog">The dataset registry.</param>
    /// <param name="observability">The observability stack, or null to discard telemetry.</param>
    /// <param name="retryPolicy">The retry policy, or null for exponential backoff with the defaults.</param>
    /// <param name="clock">The clock, or null for system time in the exchange time zone.</param>
    public B3FilesClient(
        IB3FileTransferClientFactory transferClientFactory,
        IB3FileCatalog catalog,
        IB3Observability? observability = null,
        IB3RetryPolicy? retryPolicy = null,
        IB3Clock? clock = null)
    {
        _transferClientFactory = transferClientFactory ?? throw new ArgumentNullException(nameof(transferClientFactory));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _observability = observability ?? NullObservability.Instance;
        _retryPolicy = retryPolicy ?? new B3ExponentialBackoffRetryPolicy();
        _clock = clock ?? B3SystemClock.Instance;
    }

    /// <inheritdoc />
    public async Task<B3DatasetResult<TRecord>> GetAsync<TRecord>(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        CancellationToken cancellationToken = default)
    {
        // Resolve before opening anything: a wiring mistake should not cost a connection.
        var registration = _catalog.Get(Guard(dataset));
        var remotePath = registration.ResolvePath(date);

        using var activity = StartDatasetActivity(dataset, date, remotePath);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var records = new List<TRecord>();

            await _retryPolicy.ExecuteAsync(
                nameof(GetAsync),
                async (attempt, token) =>
                {
                    // Each attempt starts from an empty buffer: a failure part-way through a download
                    // must not leave half a file merged with the retry's records.
                    records.Clear();
                    LogAttempt(attempt, remotePath);

                    using var transfer = await OpenSessionAsync(token).ConfigureAwait(false);
                    using var content = await transfer.OpenReadAsync(remotePath, token).ConfigureAwait(false);

                    var context = new B3ParseContext(dataset, date, remotePath);
                    await foreach (var record in registration.Parser
                                       .ParseAsync(content, context, token)
                                       .ConfigureAwait(false))
                    {
                        records.Add(record);
                    }

                    return true;
                },
                cancellationToken).ConfigureAwait(false);

            stopwatch.Stop();
            RecordSuccess(dataset.Name, remotePath, records.Count, stopwatch.Elapsed);
            activity.MarkSucceeded();

            return new B3DatasetResult<TRecord>(dataset, date, remotePath, records, _clock.UtcNow);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            RecordFailure(activity, ex, dataset.Name, remotePath, stopwatch.Elapsed);
            throw;
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TRecord> StreamAsync<TRecord>(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var registration = _catalog.Get(Guard(dataset));
        var remotePath = registration.ResolvePath(date);

        // Streaming deliberately does not retry: records already yielded cannot be un-yielded, so a
        // mid-file failure has no safe recovery here. Callers who need retries use GetAsync, or restart
        // the enumeration themselves.
        using var activity = StartDatasetActivity(dataset, date, remotePath);
        var stopwatch = Stopwatch.StartNew();
        var count = 0;

        using var transfer = await OpenSessionAsync(cancellationToken).ConfigureAwait(false);
        using var content = await OpenWithFailureReporting(
                transfer, remotePath, activity, dataset.Name, stopwatch, cancellationToken)
            .ConfigureAwait(false);

        var context = new B3ParseContext(dataset, date, remotePath);
        var enumerator = registration.Parser.ParseAsync(content, context, cancellationToken).GetAsyncEnumerator(cancellationToken);

        try
        {
            while (true)
            {
                TRecord current;
                try
                {
                    if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                    {
                        break;
                    }

                    current = enumerator.Current;
                }
                catch (Exception ex)
                {
                    stopwatch.Stop();
                    RecordFailure(activity, ex, dataset.Name, remotePath, stopwatch.Elapsed);
                    throw;
                }

                count++;
                yield return current;
            }
        }
        finally
        {
            await enumerator.DisposeAsync().ConfigureAwait(false);
        }

        stopwatch.Stop();
        RecordSuccess(dataset.Name, remotePath, count, stopwatch.Elapsed);
        activity.MarkSucceeded();
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync<TRecord>(
        B3Dataset<TRecord> dataset,
        TradeDate date,
        CancellationToken cancellationToken = default)
    {
        var registration = _catalog.Get(Guard(dataset));
        var remotePath = registration.ResolvePath(date);

        return await _retryPolicy.ExecuteAsync(
            nameof(ExistsAsync),
            async (_, token) =>
            {
                using var transfer = await OpenSessionAsync(token).ConfigureAwait(false);
                return await transfer.ExistsAsync(remotePath, token).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<B3RemoteEntry>> ListAsync(
        string remotePath,
        CancellationToken cancellationToken = default)
    {
        if (remotePath is null)
        {
            throw new ArgumentNullException(nameof(remotePath));
        }

        using var activity = _observability.Tracer.StartActivity(ListActivityName);
        activity.SetTag("b3.remote_path", remotePath);

        try
        {
            var entries = await _retryPolicy.ExecuteAsync(
                nameof(ListAsync),
                async (_, token) =>
                {
                    using var transfer = await OpenSessionAsync(token).ConfigureAwait(false);
                    return await transfer.ListAsync(remotePath, token).ConfigureAwait(false);
                },
                cancellationToken).ConfigureAwait(false);

            activity.MarkSucceeded();
            return entries;
        }
        catch (Exception ex)
        {
            activity.MarkFailed(ex);
            _observability.Logger.Error(ex, "Listing {RemotePath} failed", remotePath);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<Stream> OpenRawAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        if (remotePath is null)
        {
            throw new ArgumentNullException(nameof(remotePath));
        }

        using var activity = _observability.Tracer.StartActivity(OpenRawActivityName);
        activity.SetTag("b3.remote_path", remotePath);

        try
        {
            var stream = await _retryPolicy.ExecuteAsync(
                nameof(OpenRawAsync),
                async (_, token) =>
                {
                    // The transfer session is disposed here, so the content is copied into a buffer the
                    // caller owns outright. Otherwise the returned stream would outlive its connection.
                    using var transfer = await OpenSessionAsync(token).ConfigureAwait(false);
                    using var content = await transfer.OpenReadAsync(remotePath, token).ConfigureAwait(false);

                    var buffer = new MemoryStream();
                    await content.CopyToAsync(buffer, 81920, token).ConfigureAwait(false);
                    buffer.Position = 0;
                    return buffer;
                },
                cancellationToken).ConfigureAwait(false);

            activity.MarkSucceeded();
            return stream;
        }
        catch (Exception ex)
        {
            activity.MarkFailed(ex);
            _observability.Logger.Error(ex, "Downloading {RemotePath} failed", remotePath);
            throw;
        }
    }

    private static B3Dataset<TRecord> Guard<TRecord>(B3Dataset<TRecord> dataset) =>
        dataset ?? throw new ArgumentNullException(nameof(dataset));

    private async Task<IB3FileTransferClient> OpenSessionAsync(CancellationToken cancellationToken)
    {
        var transfer = _transferClientFactory.Create();

        try
        {
            await transfer.ConnectAsync(cancellationToken).ConfigureAwait(false);
            return transfer;
        }
        catch
        {
            transfer.Dispose();
            throw;
        }
    }

    private async Task<Stream> OpenWithFailureReporting(
        IB3FileTransferClient transfer,
        string remotePath,
        IB3ActivityScope activity,
        string datasetName,
        Stopwatch stopwatch,
        CancellationToken cancellationToken)
    {
        try
        {
            return await transfer.OpenReadAsync(remotePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            RecordFailure(activity, ex, datasetName, remotePath, stopwatch.Elapsed);
            throw;
        }
    }

    private IB3ActivityScope StartDatasetActivity(B3Dataset dataset, TradeDate date, string remotePath)
    {
        var activity = _observability.Tracer.StartActivity(DatasetActivityName);
        activity.SetTag("b3.dataset", dataset.Name);
        activity.SetTag("b3.trade_date", date.ToString());
        activity.SetTag("b3.remote_path", remotePath);
        return activity;
    }

    private void LogAttempt(int attempt, string remotePath)
    {
        if (attempt > 1)
        {
            _observability.Logger.Warning("Retrying {RemotePath} (attempt {Attempt})", remotePath, attempt);
        }
    }

    private void RecordSuccess(string datasetName, string remotePath, int recordCount, TimeSpan elapsed)
    {
        var tags = Tags(datasetName);
        _observability.Metrics.Count("b3.files.dataset.reads", 1, tags);
        _observability.Metrics.Count("b3.files.dataset.records", recordCount, tags);
        _observability.Metrics.Record("b3.files.dataset.duration_ms", elapsed.TotalMilliseconds, tags);

        _observability.Logger.Information(
            "Read {RecordCount} record(s) for {Dataset} from {RemotePath} in {ElapsedMs}ms",
            recordCount,
            datasetName,
            remotePath,
            (long)elapsed.TotalMilliseconds);
    }

    private void RecordFailure(IB3ActivityScope activity, Exception exception, string datasetName, string remotePath, TimeSpan elapsed)
    {
        activity.MarkFailed(exception);

        var tags = Tags(datasetName);
        _observability.Metrics.Count("b3.files.dataset.failures", 1, tags);
        _observability.Metrics.Record("b3.files.dataset.duration_ms", elapsed.TotalMilliseconds, tags);

        _observability.Logger.Error(
            exception,
            "Reading {Dataset} from {RemotePath} failed after {ElapsedMs}ms",
            datasetName,
            remotePath,
            (long)elapsed.TotalMilliseconds);
    }

    private static IReadOnlyList<KeyValuePair<string, object?>> Tags(string datasetName) =>
        new[] { new KeyValuePair<string, object?>("dataset", datasetName) };
}
