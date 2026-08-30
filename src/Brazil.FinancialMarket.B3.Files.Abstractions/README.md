# Brazil.FinancialMarket.B3.Files.Abstractions

Dependency-free contracts for the `Brazil.FinancialMarket.B3.Files` stack.

Reference this package from a library that needs to *depend on* the B3 file abstractions without dragging in
an implementation — a domain assembly that takes an `IB3FilesClient`, or an adapter that provides a
transport or an observability stack.

Targets `net10.0` and `netstandard2.0`. It has no third-party dependencies at all (only the BCL polyfills
`netstandard2.0` needs for `IAsyncEnumerable`).

## What's in it

**Domain** — `TradeDate` (a calendar date with no time and no zone, available on `netstandard2.0` where
`DateOnly` is not), `B3Dataset<TRecord>`, `B3DatasetResult<TRecord>`, `B3PathTemplate`, `B3RemoteEntry`, and
the market records (`CdiAverageRate`, `DiIndex`, `B3ScalarValue`).

**Ports** — the seams the core library is written against:

| Port | Implement it to… |
| --- | --- |
| `IB3FileTransferClient` / `IB3FileTransferClientFactory` | supply your own transfer stack |
| `IB3Logger`, `IB3Metrics`, `IB3Tracer`, `IB3Observability` | supply your own observability stack |
| `IB3FileParser<TRecord>` | teach the library a new file layout |
| `IB3FileCatalog` | control which datasets exist and where they live |
| `IB3RetryPolicy` | delegate retries to Polly or a platform pipeline |
| `IB3Clock` | make "today" deterministic, in the exchange's time zone |

**Exceptions** — `B3FilesException` and its subtypes, so a caller can catch the whole stack with one
`catch` without also swallowing unrelated failures.

Everything is nullable-annotated and XML-documented.

## Usage

You normally don't install this directly — `Brazil.FinancialMarket.B3.Files` brings it in. Install it on its
own when you want the contracts and nothing else:

```csharp
public interface IRateSource
{
    Task<decimal> GetCdiAsync(TradeDate date, CancellationToken ct);
}
```

See the `Brazil.FinancialMarket.B3.Files` package README for the full picture.

## License

MIT.
