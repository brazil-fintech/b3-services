# Brazil.FinancialMarket.B3.Files.Observability.Serilog

Serilog observability for [`Brazil.FinancialMarket.B3.Files`](https://www.nuget.org/packages/Brazil.FinancialMarket.B3.Files).

Targets `net10.0` and `netstandard2.0`.

## Install

```shell
dotnet add package Brazil.FinancialMarket.B3.Files.Observability.Serilog
```

## Use

```csharp
services.AddB3Files()
        .UseFtp()
        .UseSerilog();          // uses Serilog.Log.Logger
```

Or pass a specific logger:

```csharp
services.AddB3Files().UseFtp().UseSerilog(myLogger);
```

## Structure is preserved

Message templates reach Serilog **unformatted**, so the holes stay queryable properties rather than becoming
part of a flattened string:

```
Read {RecordCount} record(s) for {Dataset} from {RemotePath} in {ElapsedMs}ms
```

gives you `Dataset`, `RemotePath`, `RecordCount` and `ElapsedMs` as fields in Seq, Elasticsearch or
whichever sink you use. Records are stamped with
`SourceContext = "Brazil.FinancialMarket.B3.Files"`, so you can level-filter the library independently:

```csharp
new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Brazil.FinancialMarket.B3.Files", LogEventLevel.Debug)
```

Levels map one-for-one onto `LogEventLevel`; nothing is invented or dropped.

## Activity tracing

Off by default, because a host with a real tracing backend should not have the same spans reported twice.
Turn it on when Serilog *is* your observability budget:

```csharp
services.AddB3Files().UseFtp().UseSerilog(includeActivityTracing: true);
```

Each operation then emits one event on completion carrying its duration and tags (`b3.dataset`,
`b3.remote_path`, `b3.trade_date`), at `Error` level if it failed.

This is not distributed tracing — there is no trace id and no propagation. For OpenTelemetry, implement
`IB3Tracer` over `ActivitySource` and register it with `UseObservability(...)`.

## Metrics

Serilog is not a metrics system, so metrics stay inert unless you supply a port:

```csharp
services.AddB3Files().UseFtp().UseSerilog(metrics: new MyPrometheusMetrics());
```

## License

MIT.
