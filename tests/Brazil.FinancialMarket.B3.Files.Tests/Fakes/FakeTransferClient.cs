using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Parsing;
using Brazil.FinancialMarket.B3.Files.Transfer;

namespace Brazil.FinancialMarket.B3.Files.Tests.Fakes;

/// <summary>An in-memory remote file server, so orchestration can be tested without a network.</summary>
internal sealed class FakeRemoteServer
{
    private readonly ConcurrentDictionary<string, byte[]> _files =
        new ConcurrentDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

    public FakeRemoteServer AddFile(string path, string content, Encoding? encoding = null)
    {
        _files[Normalise(path)] = (encoding ?? B3Encodings.Latin1).GetBytes(content);
        return this;
    }

    /// <summary>Failures to raise for a path, consumed one per call, before the file is served.</summary>
    public ConcurrentDictionary<string, Queue<Exception>> ScriptedFailures { get; } =
        new ConcurrentDictionary<string, Queue<Exception>>(StringComparer.OrdinalIgnoreCase);

    public List<string> OpenReadCalls { get; } = new List<string>();

    public int ClientsCreated { get; private set; }

    public int ClientsDisposed { get; private set; }

    public int Connections { get; private set; }

    public FakeRemoteServer FailNextOpenRead(string path, params Exception[] failures)
    {
        ScriptedFailures[Normalise(path)] = new Queue<Exception>(failures);
        return this;
    }

    public IB3FileTransferClientFactory Factory => new FakeTransferClientFactory(this);

    internal static string Normalise(string path) => path.Replace('\\', '/').TrimStart('/');

    internal byte[] Read(string path)
    {
        var key = Normalise(path);

        if (ScriptedFailures.TryGetValue(key, out var failures))
        {
            lock (failures)
            {
                if (failures.Count > 0)
                {
                    throw failures.Dequeue();
                }
            }
        }

        if (!_files.TryGetValue(key, out var bytes))
        {
            throw B3FileNotFoundException.ForPath(path);
        }

        return bytes;
    }

    internal bool Exists(string path) => _files.ContainsKey(Normalise(path));

    internal IReadOnlyList<B3RemoteEntry> List(string path)
    {
        var prefix = Normalise(path);
        prefix = prefix.Length == 0 ? string.Empty : prefix.TrimEnd('/') + "/";

        return _files.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(key => key.Substring(prefix.Length))
            .Where(rest => rest.Length > 0 && !rest.Contains('/'))
            .OrderBy(name => name, StringComparer.Ordinal)
            .Select(name => new B3RemoteEntry(name, prefix + name, B3RemoteEntryKind.File, _files[prefix + name].Length))
            .ToArray();
    }

    internal void NoteCreated() => ClientsCreated++;

    internal void NoteDisposed() => ClientsDisposed++;

    internal void NoteConnected() => Connections++;
}

internal sealed class FakeTransferClientFactory : IB3FileTransferClientFactory
{
    private readonly FakeRemoteServer _server;

    public FakeTransferClientFactory(FakeRemoteServer server) => _server = server;

    public IB3FileTransferClient Create()
    {
        _server.NoteCreated();
        return new FakeTransferClient(_server);
    }
}

internal sealed class FakeTransferClient : IB3FileTransferClient
{
    private readonly FakeRemoteServer _server;
    private bool _disposed;

    public FakeTransferClient(FakeRemoteServer server) => _server = server;

    public bool IsConnected { get; private set; }

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (!IsConnected)
        {
            IsConnected = true;
            _server.NoteConnected();
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<B3RemoteEntry>> ListAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        return Task.FromResult(_server.List(remotePath));
    }

    public Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        return Task.FromResult(_server.Exists(remotePath));
    }

    public Task<Stream> OpenReadAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        lock (_server.OpenReadCalls)
        {
            _server.OpenReadCalls.Add(FakeRemoteServer.Normalise(remotePath));
        }

        return Task.FromResult<Stream>(new MemoryStream(_server.Read(remotePath), writable: false));
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            IsConnected = false;
            _server.NoteDisposed();
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(FakeTransferClient));
        }
    }
}
