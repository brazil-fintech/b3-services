# Brazil.FinancialMarket.B3.Files

[![CI](https://github.com/brazil-fintech/b3-services/actions/workflows/ci.yml/badge.svg)](https://github.com/brazil-fintech/b3-services/actions/workflows/ci.yml)

A .NET library for consuming the **B3/CETIP public file distribution** (`ftp-t.cetip.com.br/Public`) as
strongly typed records — the first of a family of libraries for Brazilian financial-market file
integrations.

Built for reuse across APIs, workers and other libraries: the client is transport-agnostic and
observability-agnostic, and every published file layout is registered as data rather than hard-coded.

Targets **.NET 10** and **.NET Standard 2.0**.

## Packages

| Package | What it is |
| --- | --- |
| `Brazil.FinancialMarket.B3.Files` | The client, parsers, catalog and DI wiring |
| `Brazil.FinancialMarket.B3.Files.Abstractions` | Contracts only, zero third-party dependencies |
| `Brazil.FinancialMarket.B3.Files.Transfer.Ftp` | FTP/FTPS transport (BCL only, no dependencies) |
| `Brazil.FinancialMarket.B3.Files.Transfer.SshNet` | SFTP transport via SSH.NET (Renci) |
| `Brazil.FinancialMarket.B3.Files.Observability.Serilog` | Serilog logging and activity tracing |

Take the core plus whichever transport and observability you want. A consumer who wants neither of the
shipped adapters implements two small interfaces and takes no extra dependency at all.

## Quick start

```shell
dotnet add package Brazil.FinancialMarket.B3.Files
dotnet add package Brazil.FinancialMarket.B3.Files.Transfer.Ftp
dotnet add package Brazil.FinancialMarket.B3.Files.Observability.Serilog
```

```csharp
services.AddB3Files()   // IB3FilesClient + the shipped dataset catalog
        .UseFtp()       // ftp-t.cetip.com.br, anonymous, /Public
        .UseSerilog();
```

```csharp
public sealed class CdiWorker(IB3FilesClient files, ILogger<CdiWorker> log)
{
    public async Task RunAsync(TradeDate date, CancellationToken ct)
    {
        if (!await files.ExistsAsync(B3PublicDatasets.CdiAverageRate, date, ct))
        {
            log.LogInformation("CDI for {Date} is not published yet", date);
            return;
        }

        var rate = (await files.GetAsync(B3PublicDatasets.CdiAverageRate, date, ct)).Single();
        log.LogInformation("CDI {Date}: {Rate}% p.a.", rate.Date, rate.AnnualRatePercent);
    }
}
```

## Architecture

Clean architecture, with dependencies pointing inwards only:

```
                 ┌──────────────────────────────────────────────┐
   consumers ───▶│  IB3FilesClient          (application port)  │
                 └───────────────────┬──────────────────────────┘
                                     │
                 ┌───────────────────▼──────────────────────────┐
                 │  B3FilesClient           (application)       │
                 │  resolve → transfer → retry → parse          │
                 └───┬──────────┬──────────┬──────────┬─────────┘
                     │          │          │          │
              ┌──────▼───┐ ┌────▼─────┐ ┌──▼──────┐ ┌─▼──────────────┐
              │ Catalog  │ │ Transfer │ │ Parsing │ │ Observability  │   ports
              └──────────┘ └────┬─────┘ └─────────┘ └─┬──────────────┘
                                │                     │
                          ┌─────▼──────┐        ┌─────▼──────┐
                          │ FTP / SFTP │        │  Serilog   │       adapters
                          └────────────┘        └────────────┘
```

`B3FilesClient` owns the *sequence* of a read and nothing else. It does not know FTP from SFTP, Serilog from
OpenTelemetry, or one file layout from another — each is behind a port it was handed. That is what makes the
whole thing testable without a network: the suite runs against an in-memory remote server and never opens a
socket.

Applied deliberately:

- **Single responsibility** — framing (`B3TextFileReader`), layout (delimited / fixed-width / scalar),
  projection (`B3ProjectingParser`) and orchestration are four separate types, not one parser class.
- **Open/closed** — a new dataset is a `catalog.Add(...)` call; a new transport or logging stack is one
  interface implementation. Neither requires a change to this library.
- **Liskov** — `B3NoRetryPolicy` and `NullObservability` are drop-in substitutes that change nothing but
  behaviour.
- **Interface segregation** — the transport port has four members; observability is split into logger,
  metrics and tracer so a host can adopt one and leave the others inert.
- **Dependency inversion** — the core package references no transfer library and no logging library.

## Extending it

The distribution carries far more files than this library ships parsers for. Adding one is configuration:

```csharp
services.AddB3Files(catalog => catalog.Add(
    MyDatasets.Debentures,
    "Debentures/{yyyyMMdd}.txt",
    B3Parsers.Delimited(row => new DebentureQuote(
        Code:  row["CODIGO"],
        Price: row.GetDecimal("PU"),
        Date:  row.GetDate("DATA", "ddMMyyyy")),
        new B3TextFileOptions { HasHeaderRow = true, TrailerLines = 1 })));
```

Or repoint one of the shipped datasets at a mirror without touching call sites:

```csharp
services.AddB3Files(catalog => catalog.Replace(
    B3PublicDatasets.CdiAverageRate, "mirror/cdi/{yyyyMMdd}.txt", myParser));
```

For a file with no parser at all, `OpenRawAsync` hands back the bytes.

## Repository layout

```
src/
  Brazil.FinancialMarket.B3.Files.Abstractions/     domain + ports, no dependencies
  Brazil.FinancialMarket.B3.Files/                  parsers, catalog, client, DI
  Brazil.FinancialMarket.B3.Files.Transfer.Ftp/     FTP adapter
  Brazil.FinancialMarket.B3.Files.Transfer.SshNet/  SFTP adapter
  Brazil.FinancialMarket.B3.Files.Observability.Serilog/
tests/                                              one suite per package
```

## Building

```shell
dotnet build
dotnet test          # 331 tests, no network required
dotnet pack -c Release
```

Requires the .NET 10 SDK (see `global.json`). Central package management is in `Directory.Packages.props`;
shared build and NuGet metadata in `Directory.Build.props`. Warnings are errors.

## Publishing

CI packs on every build and publishes to NuGet on a `v*` tag, gated behind the `nuget` GitHub environment
(add a required reviewer there for a human in the loop). Set the `NUGET_API_KEY` secret.

```shell
git tag v1.0.0 && git push origin v1.0.0
```

## Known limitations

**The shipped dataset definitions are unverified against the live server.** The B3/CETIP public distribution
has no versioned contract — directory names, file names and numeric scaling have all changed over the years
without announcement, and the endpoint was not reachable from the environment this library was built in.
Treat `B3PublicCatalog` as a starting point and verify its paths and scales
(`CdiAverageRatePath`, `CdiRateDecimalPlaces`, …) against your own environment. They are deliberately
expressed as data so a correction is a one-line `catalog.Replace(...)` in your composition root, not a wait
for a new release.

The parsing engines, transports, retry behaviour and orchestration are all covered by tests and do not
depend on those assumptions.

## License

MIT.
