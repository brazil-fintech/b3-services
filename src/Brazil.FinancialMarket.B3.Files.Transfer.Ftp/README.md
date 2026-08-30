# Brazil.FinancialMarket.B3.Files.Transfer.Ftp

FTP and FTPS transport for [`Brazil.FinancialMarket.B3.Files`](https://www.nuget.org/packages/Brazil.FinancialMarket.B3.Files).

This is the transport that speaks to the B3/CETIP public distribution at `ftp-t.cetip.com.br`. It is built
on the BCL FTP client and brings **no third-party dependencies**.

Targets `net10.0` and `netstandard2.0`.

## Install

```shell
dotnet add package Brazil.FinancialMarket.B3.Files.Transfer.Ftp
```

## Use

```csharp
services.AddB3Files()
        .UseFtp();   // ftp-t.cetip.com.br, anonymous, root /Public
```

With explicit settings:

```csharp
services.AddB3Files()
        .UseFtp(settings =>
        {
            settings.Host             = "ftp.example.com";
            settings.Port             = 21;
            settings.UserName         = "reader";
            settings.Password         = "s3cret";
            settings.RootPath         = "/Public";
            settings.UseSsl           = true;    // FTPS (explicit TLS)
            settings.UsePassiveMode   = true;
            settings.ConnectTimeout   = TimeSpan.FromSeconds(30);
            settings.OperationTimeout = TimeSpan.FromMinutes(5);
        });
```

Settings are validated at registration, so a typo fails at startup rather than on the first scheduled run.

## Behaviour worth knowing

**One session per operation.** The BCL FTP client is request-scoped, so each operation opens its own control
connection and `ConnectAsync` validates credentials with a cheap `PWD` instead of holding a socket. That is
what lets a singleton client perform concurrent reads without a connection pool going stale.

**Directory listings.** `LIST` has no standard output format. Both the Unix long listing (vsftpd, ProFTPD,
pure-ftpd) and the DOS listing (IIS) are parsed, including sizes, timestamps, directories and symlinks; an
unrecognised line degrades to a bare name rather than being dropped.

**Status codes.** `550` becomes `B3FileNotFoundException` — which the default retry policy deliberately does
*not* retry, because "not published yet" will not resolve in the next 500 ms. Authentication failures are
reported as such; everything else becomes a retryable `B3TransferException`.

**Streaming.** `OpenReadAsync` hands back a stream that owns its FTP response, so a large file is not
buffered in memory.

## Why the obsolete BCL client?

`FtpWebRequest` is marked obsolete but remains the only FTP client in the BCL, and it works. Taking a
third-party dependency here would defeat the point of a dependency-free transport package. If you would
rather use FluentFTP or another library, implement `IB3FileTransferClient` over it and register it with
`UseTransferClientFactory(...)` — the core library never references FTP directly.

## License

MIT.
