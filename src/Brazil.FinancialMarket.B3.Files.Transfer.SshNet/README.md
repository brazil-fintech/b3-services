# Brazil.FinancialMarket.B3.Files.Transfer.SshNet

SFTP transport for [`Brazil.FinancialMarket.B3.Files`](https://www.nuget.org/packages/Brazil.FinancialMarket.B3.Files),
built on [SSH.NET](https://www.nuget.org/packages/SSH.NET) (Renci.SshNet).

Use it for the B3 partner and counterparty endpoints served over SSH rather than plain FTP.

Targets `net10.0` and `netstandard2.0`.

## Install

```shell
dotnet add package Brazil.FinancialMarket.B3.Files.Transfer.SshNet
```

## Use

```csharp
services.AddB3Files()
        .UseSftp(settings =>
        {
            settings.Host                       = "sftp.partner.example";
            settings.Port                       = 22;
            settings.UserName                   = "b3-reader";
            settings.PrivateKeyPath             = "/etc/secrets/b3_ed25519";
            settings.PrivateKeyPassphrase       = passphrase;   // omit for an unencrypted key
            settings.RootPath                   = "/Public";
            settings.TrustedHostKeyFingerprints = new[] { "SHA256:n3xVHDPn0zM7Yk6cU9nVN3fRXqUcvJ9wZ4uH1sVtQ2A=" };
        });
```

Password authentication works too — set `Password` instead of, or alongside, `PrivateKeyPath`. When both are
present, the key is offered first.

Unlike the FTP package, there are **no anonymous defaults**: host, user name and a credential are all
required, and are validated at registration — including reading the private key — so a misconfiguration
fails while the process is starting rather than at 03:00 on the first scheduled run.

## Host-key pinning

SSH.NET trusts any host key unless the application says otherwise, which leaves a first connect open to an
active man-in-the-middle. Pin the expected fingerprints to close that:

```shell
ssh-keyscan -t ed25519 sftp.partner.example | ssh-keygen -lf -
```

Pass the `SHA256:` value (prefix and base64 padding are both optional) in
`TrustedHostKeyFingerprints`. An empty array — the default — trusts any key, so pinning is opt-in.

## Behaviour worth knowing

**One session per operation.** An SSH channel is a single conversation, so the factory creates a client per
operation and disposes it afterwards. A singleton `IB3FilesClient` can still read concurrently.

**Error mapping.** `SftpPathNotFoundException` becomes `B3FileNotFoundException`, which the default retry
policy does not retry. Permission, authentication, timeout and connection failures become
`B3TransferException`, which it does.

**Bring your own SSH.NET client.** `new B3SftpTransferClient(settings, sftpClient)` wraps an `ISftpClient`
you configured yourself — a proxy, a custom key exchange, a pool — and leaves ownership with you.

## License

MIT.
