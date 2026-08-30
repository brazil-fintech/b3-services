using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Catalog;
using Brazil.FinancialMarket.B3.Files.Client;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Domain.MarketData;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Resilience;
using Brazil.FinancialMarket.B3.Files.Tests.Fakes;
using Brazil.FinancialMarket.B3.Files.Time;

namespace Brazil.FinancialMarket.B3.Files.Tests.Client;

public sealed class B3FilesClientTests
{
    private static readonly TradeDate Date = new TradeDate(2026, 8, 28);
    private static readonly B3Dataset<CdiAverageRate> Cdi = new B3Dataset<CdiAverageRate>("test.cdi");
    private static readonly B3Dataset<B3DelimitedRecord> Rows = new B3Dataset<B3DelimitedRecord>("test.rows");
    private static readonly B3Dataset<string> Unregistered = new B3Dataset<string>("test.nope");

    private readonly FakeRemoteServer _server = new FakeRemoteServer();
    private readonly RecordingObservability _observability = new RecordingObservability();

    private B3FilesClient CreateClient(IB3RetryPolicy? retryPolicy = null)
    {
        var catalog = new B3FileCatalogBuilder()
            .Add(
                Cdi,
                "MediaCDI/{yyyyMMdd}.txt",
                B3Parsers.SingleValue((text, context) =>
                    new CdiAverageRate(context.Date, B3NumberFormat.ParseImpliedDecimal(text, 5))),
                "average CDI rate")
            .Add(Rows, "Rows/{yyyyMMdd}.csv", B3Parsers.Delimited())
            .Build();

        return new B3FilesClient(
            _server.Factory,
            catalog,
            _observability,
            retryPolicy ?? B3NoRetryPolicy.Instance,
            new B3FixedClock(new DateTimeOffset(2026, 8, 28, 21, 0, 0, TimeSpan.Zero), Date));
    }

    // ---- happy paths -------------------------------------------------------

    [Fact]
    public async Task GetAsync_downloads_parses_and_reports_provenance()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000\n");

        var result = await CreateClient().GetAsync(Cdi, Date);

        Assert.Equal(13.90000m, result.Single().AnnualRatePercent);
        Assert.Equal(Date, result.Date);
        Assert.Equal("MediaCDI/20260828.txt", result.RemotePath);
        Assert.Same(Cdi, result.Dataset);
        Assert.Equal(new DateTimeOffset(2026, 8, 28, 21, 0, 0, TimeSpan.Zero), result.RetrievedAtUtc);
    }

    [Fact]
    public async Task GetAsync_materialises_every_record_in_file_order()
    {
        _server.AddFile("Rows/20260828.csv", "a;1\nb;2\nc;3");

        var result = await CreateClient().GetAsync(Rows, Date);

        Assert.Equal(3, result.Count);
        Assert.Equal(new[] { "a", "b", "c" }, result.Select(r => r[0]));
    }

    [Fact]
    public async Task StreamAsync_yields_records_without_materialising_them()
    {
        _server.AddFile("Rows/20260828.csv", "a;1\nb;2");

        var seen = new List<string>();
        await foreach (var row in CreateClient().StreamAsync(Rows, Date))
        {
            seen.Add(row[0]);
        }

        Assert.Equal(new[] { "a", "b" }, seen);
    }

    [Fact]
    public async Task ExistsAsync_reports_whether_the_file_has_been_published()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");
        var client = CreateClient();

        Assert.True(await client.ExistsAsync(Cdi, Date));
        Assert.False(await client.ExistsAsync(Cdi, Date.AddDays(1)));
    }

    [Fact]
    public async Task ListAsync_returns_the_directory_contents()
    {
        _server.AddFile("MediaCDI/20260828.txt", "1").AddFile("MediaCDI/20260827.txt", "2");

        var entries = await CreateClient().ListAsync("MediaCDI");

        Assert.Equal(new[] { "20260827.txt", "20260828.txt" }, entries.Select(e => e.Name));
    }

    [Fact]
    public async Task OpenRawAsync_hands_back_the_unparsed_bytes()
    {
        _server.AddFile("Public/whatever.bin", "raw content");

        using var stream = await CreateClient().OpenRawAsync("Public/whatever.bin");
        using var reader = new StreamReader(stream, B3Encodings.Latin1);

        Assert.Equal("raw content", await reader.ReadToEndAsync());
    }

    // ---- failure paths -----------------------------------------------------

    [Fact]
    public async Task An_unregistered_dataset_fails_before_any_transfer_is_attempted()
    {
        await Assert.ThrowsAsync<B3DatasetNotRegisteredException>(() => CreateClient().GetAsync(Unregistered, Date));

        Assert.Equal(0, _server.ClientsCreated);
    }

    [Fact]
    public async Task A_missing_file_surfaces_as_a_not_found_error()
    {
        var ex = await Assert.ThrowsAsync<B3FileNotFoundException>(() => CreateClient().GetAsync(Cdi, Date));

        Assert.Equal("MediaCDI/20260828.txt", ex.RemotePath);
    }

    [Fact]
    public async Task A_bad_layout_surfaces_as_a_parse_error_naming_the_file()
    {
        _server.AddFile("MediaCDI/20260828.txt", "NOT-A-NUMBER");

        var ex = await Assert.ThrowsAsync<B3ParseException>(() => CreateClient().GetAsync(Cdi, Date));

        Assert.Equal("MediaCDI/20260828.txt", ex.RemotePath);
    }

    // ---- lifetime ----------------------------------------------------------

    [Fact]
    public async Task Each_operation_uses_its_own_connection_and_disposes_it()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");
        var client = CreateClient();

        await client.GetAsync(Cdi, Date);
        await client.GetAsync(Cdi, Date);

        Assert.Equal(2, _server.ClientsCreated);
        Assert.Equal(2, _server.ClientsDisposed);
        Assert.Equal(2, _server.Connections);
    }

    [Fact]
    public async Task The_transfer_client_is_disposed_even_when_parsing_fails()
    {
        _server.AddFile("MediaCDI/20260828.txt", "NOT-A-NUMBER");

        await Assert.ThrowsAsync<B3ParseException>(() => CreateClient().GetAsync(Cdi, Date));

        Assert.Equal(1, _server.ClientsDisposed);
    }

    [Fact]
    public async Task The_transfer_client_survives_until_a_stream_is_fully_consumed()
    {
        _server.AddFile("Rows/20260828.csv", "a;1\nb;2\nc;3");
        var client = CreateClient();

        var enumerator = client.StreamAsync(Rows, Date).GetAsyncEnumerator();
        try
        {
            Assert.True(await enumerator.MoveNextAsync());
            Assert.Equal(0, _server.ClientsDisposed);
        }
        finally
        {
            await enumerator.DisposeAsync();
        }

        Assert.Equal(1, _server.ClientsDisposed);
    }

    [Fact]
    public async Task Abandoning_a_stream_early_still_disposes_the_transfer_client()
    {
        _server.AddFile("Rows/20260828.csv", "a;1\nb;2\nc;3");

        await foreach (var _ in CreateClient().StreamAsync(Rows, Date))
        {
            break;
        }

        Assert.Equal(1, _server.ClientsDisposed);
    }

    // ---- resilience --------------------------------------------------------

    [Fact]
    public async Task A_transient_transfer_failure_is_retried_through_the_policy()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");
        _server.FailNextOpenRead("MediaCDI/20260828.txt", new B3TransferException("data channel reset"));

        var policy = new B3ExponentialBackoffRetryPolicy(
            new B3RetryOptions { MaxAttempts = 3, JitterRatio = 0 },
            delay: static (_, _) => Task.CompletedTask);

        var result = await CreateClient(policy).GetAsync(Cdi, Date);

        Assert.Equal(13.90000m, result.Single().AnnualRatePercent);
        Assert.Equal(2, _server.OpenReadCalls.Count);
        Assert.Equal(2, _server.ClientsCreated);
    }

    [Fact]
    public async Task A_retry_uses_a_fresh_connection_rather_than_the_failed_one()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");
        _server.FailNextOpenRead("MediaCDI/20260828.txt", new B3TransferException("socket closed"));

        var policy = new B3ExponentialBackoffRetryPolicy(
            new B3RetryOptions { MaxAttempts = 2, JitterRatio = 0 },
            delay: static (_, _) => Task.CompletedTask);

        await CreateClient(policy).GetAsync(Cdi, Date);

        Assert.Equal(2, _server.Connections);
        Assert.Equal(2, _server.ClientsDisposed);
    }

    // ---- observability -----------------------------------------------------

    [Fact]
    public async Task A_successful_read_is_traced_with_the_dataset_and_path()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");

        await CreateClient().GetAsync(Cdi, Date);

        var activity = Assert.Single(_observability.Activities);
        Assert.Equal("B3.Files.GetDataset", activity.Name);
        Assert.Equal("test.cdi", activity.Tags["b3.dataset"]);
        Assert.Equal("MediaCDI/20260828.txt", activity.Tags["b3.remote_path"]);
        Assert.Equal("2026-08-28", activity.Tags["b3.trade_date"]);
        Assert.True(activity.Succeeded);
        Assert.True(activity.Disposed);
    }

    [Fact]
    public async Task A_failed_read_marks_the_activity_and_logs_an_error()
    {
        await Assert.ThrowsAsync<B3FileNotFoundException>(() => CreateClient().GetAsync(Cdi, Date));

        var activity = Assert.Single(_observability.Activities);
        Assert.IsType<B3FileNotFoundException>(activity.Failure);
        Assert.True(activity.Disposed);
        Assert.Contains(_observability.Logs, log => log.Level == B3LogLevel.Error);
    }

    [Fact]
    public async Task Counters_and_durations_are_recorded_for_a_successful_read()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");

        await CreateClient().GetAsync(Cdi, Date);

        Assert.Contains(_observability.Metrics, m => m.Name == "b3.files.dataset.reads" && m.IsCounter);
        Assert.Contains(_observability.Metrics, m => m.Name == "b3.files.dataset.duration_ms" && !m.IsCounter);
        Assert.Contains(_observability.Metrics, m => m.Name == "b3.files.dataset.records" && m.IsCounter);
    }

    [Fact]
    public async Task A_failed_read_increments_the_failure_counter()
    {
        await Assert.ThrowsAsync<B3FileNotFoundException>(() => CreateClient().GetAsync(Cdi, Date));

        Assert.Contains(_observability.Metrics, m => m.Name == "b3.files.dataset.failures" && m.IsCounter);
    }

    [Fact]
    public async Task Nothing_is_logged_when_the_level_is_disabled()
    {
        _server.AddFile("MediaCDI/20260828.txt", "01390000");
        _observability.MinimumLevel = B3LogLevel.Fatal;

        await CreateClient().GetAsync(Cdi, Date);

        Assert.Empty(_observability.Logs);
    }

    // ---- guards ------------------------------------------------------------

    [Fact]
    public void Constructor_rejects_missing_collaborators()
    {
        var catalog = B3FileCatalog.Empty;

        Assert.Throws<ArgumentNullException>(() =>
            new B3FilesClient(null!, catalog, _observability, B3NoRetryPolicy.Instance, B3SystemClock.Instance));
        Assert.Throws<ArgumentNullException>(() =>
            new B3FilesClient(_server.Factory, null!, _observability, B3NoRetryPolicy.Instance, B3SystemClock.Instance));
    }

    [Fact]
    public void Constructor_defaults_the_optional_collaborators()
    {
        var client = new B3FilesClient(_server.Factory, B3FileCatalog.Empty);

        Assert.NotNull(client);
    }

    [Fact]
    public async Task Operations_reject_a_null_dataset()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => CreateClient().GetAsync<string>(null!, Date));
    }

    [Fact]
    public async Task Cancellation_propagates_out_of_a_stream()
    {
        _server.AddFile("Rows/20260828.csv", "a;1\nb;2");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in CreateClient().StreamAsync(Rows, Date, cts.Token))
            {
                // The token is already cancelled, so no record should ever be produced.
            }
        });

        Assert.Equal(1, _server.ClientsDisposed);
    }

    [Fact]
    public async Task Cancellation_propagates_out_of_a_read()
    {
        _server.AddFile("Rows/20260828.csv", "a;1");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient().GetAsync(Rows, Date, cts.Token));
    }
}
