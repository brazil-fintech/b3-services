# Brazil.FinancialMarket.B3.Files

Read the B3/CETIP public file distribution (`ftp-t.cetip.com.br/Public`) as strongly typed records.

This is the core package. It is **transport-agnostic** and **observability-agnostic**: you choose the
transfer stack and the logging/metrics/tracing stack, either from the companion packages or your own.

Targets `net10.0` and `netstandard2.0`, so the same client works in an ASP.NET Core API, a worker service,
and a .NET Framework library.

> Consuming from a `netstandard2.0` project? Set `<LangVersion>latest</LangVersion>` in your csproj — that
> target still defaults to C# 7.3, which predates `await foreach` and nullable annotations.

## Install

```shell
dotnet add package Brazil.FinancialMarket.B3.Files
dotnet add package Brazil.FinancialMarket.B3.Files.Transfer.Ftp        # transport
dotnet add package Brazil.FinancialMarket.B3.Files.Observability.Serilog  # optional
```

## Wire it up

```csharp
services.AddB3Files()   // registers IB3FilesClient + the shipped dataset catalog
        .UseFtp()       // ftp-t.cetip.com.br, anonymous, /Public
        .UseSerilog();  // optional; without it telemetry is discarded
```

`AddB3Files` uses `TryAdd` throughout, so anything you registered yourself wins. The one thing with no
default is the transport — resolving `IB3FilesClient` without one throws a message telling you so.

## Read a dataset

```csharp
public sealed class CdiSnapshotJob(IB3FilesClient files)
{
    public async Task<decimal> GetRateAsync(TradeDate date, CancellationToken ct)
    {
        var result = await files.GetAsync(B3PublicDatasets.CdiAverageRate, date, ct);
        return result.Single().AnnualRatePercent;   // e.g. 13.90
    }
}
```

For a large file, stream it instead of materialising it:

```csharp
await foreach (var row in files.StreamAsync(MyDatasets.Positions, date, ct))
{
    await sink.WriteAsync(row, ct);
}
```

Other operations: `ExistsAsync` (has it been published yet?), `ListAsync` (directory discovery),
`OpenRawAsync` (raw bytes, no catalog, no parsing).

## Register your own dataset

The distribution carries far more files than this package ships parsers for. Adding one is configuration,
not code:

```csharp
public static class MyDatasets
{
    public static readonly B3Dataset<DebentureQuote> Debentures = new("acme.debentures");
}

services.AddB3Files(catalog => catalog.Add(
    MyDatasets.Debentures,
    "Debentures/{yyyyMMdd}.txt",
    B3Parsers.Delimited(row => new DebentureQuote(
        Code:  row["CODIGO"],
        Price: row.GetDecimal("PU"),
        Date:  row.GetDate("DATA", "ddMMyyyy")),
        new B3TextFileOptions { HasHeaderRow = true, TrailerLines = 1 })));
```

Shipped parser engines, all of which handle Latin-1, header/trailer records, comments and blank lines:

| Factory | For |
| --- | --- |
| `B3Parsers.Delimited(...)` | Semicolon/comma-separated files, by index or column name |
| `B3Parsers.FixedWidth(layout, ...)` | Positional layouts declared with `B3FixedWidthLayout` |
| `B3Parsers.SingleValue(...)` | Files holding one value for the day |
| `B3Parsers.Create(...)` | Anything else — you supply the reader |

Path templates take any custom date format inside braces: `{yyyyMMdd}`, `{yyyy}/{MM}/{dd}`, `{ddMMyy}`.

## Choosing your own observability

Implement `IB3Logger`, `IB3Metrics` and `IB3Tracer` — or any subset; the rest stay inert:

```csharp
services.AddB3Files()
        .UseObservability(logger: new MyLogger(), metrics: new MyMetrics());
```

The library emits `b3.files.dataset.reads`, `.records`, `.failures` and `.duration_ms`, each tagged with the
dataset name, and traces each operation as `B3.Files.GetDataset`.

## Retries

Exponential backoff with jitter, three attempts by default. A missing file is **not** retried — B3 publish
after the close, so "not yet" needs a later run, not a faster loop.

```csharp
services.AddB3Files().UseFtp().UseRetryPolicy(o => { o.MaxAttempts = 5; o.BaseDelay = TimeSpan.FromSeconds(2); });
services.AddB3Files().UseFtp().WithoutRetries();   // when an outer layer already retries
```

## Errors

All derive from `B3FilesException`:

| Exception | Meaning |
| --- | --- |
| `B3FileNotFoundException` | Not published (yet). Routine — retry on a later schedule. |
| `B3TransferException` | The transfer failed. Transient by default. |
| `B3ParseException` | Layout mismatch. Names the file and the line. |
| `B3DatasetNotRegisteredException` | Wiring bug — the dataset is not in the catalog. |

## A note on the shipped dataset definitions

The B3/CETIP public distribution has no versioned contract; directory names, file names and numeric scaling
have all changed over the years without announcement. **Verify `B3PublicCatalog`'s paths and scales against
your own environment before relying on them.** They are expressed as data (`CdiAverageRatePath`,
`CdiRateDecimalPlaces`, …) precisely so a change is a one-line `catalog.Replace(...)` in your composition
root rather than a wait for a new release of this package.

## License

MIT.
