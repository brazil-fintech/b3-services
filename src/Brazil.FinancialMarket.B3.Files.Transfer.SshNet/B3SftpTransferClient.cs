using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Transfer;
using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;

namespace Brazil.FinancialMarket.B3.Files.Transfer.SshNet;

/// <summary>An <see cref="IB3FileTransferClient"/> speaking SFTP over SSH.NET (Renci.SshNet).</summary>
/// <remarks>
/// This type is not thread-safe — an SSH channel is a single conversation — and is meant to be created per
/// operation by <see cref="B3SftpTransferClientFactory"/>.
/// </remarks>
public sealed class B3SftpTransferClient : IB3FileTransferClient
{
    private readonly B3TransferSettings _settings;
    private readonly IB3Logger _logger;
    private readonly ISftpClient _client;
    private readonly bool _ownsClient;
    private bool _disposed;

    /// <summary>Initialises a client from connection settings.</summary>
    /// <param name="settings">The connection settings.</param>
    /// <param name="logger">The logging port, or null to discard logs.</param>
    public B3SftpTransferClient(B3TransferSettings settings, IB3Logger? logger = null)
        : this(settings, CreateSftpClient(settings), ownsClient: true, logger)
    {
    }

    /// <summary>Initialises a client over an SSH.NET client the caller owns.</summary>
    /// <remarks>
    /// The seam for a host that already manages its own SSH.NET configuration — a proxy, a custom key
    /// exchange, a connection pool — and for testing this adapter against a substitute.
    /// </remarks>
    /// <param name="settings">The connection settings, used for path resolution and timeouts.</param>
    /// <param name="client">The SSH.NET client. The caller keeps ownership and disposes it.</param>
    /// <param name="logger">The logging port, or null to discard logs.</param>
    public B3SftpTransferClient(B3TransferSettings settings, ISftpClient client, IB3Logger? logger = null)
        : this(settings, client, ownsClient: false, logger)
    {
    }

    private B3SftpTransferClient(B3TransferSettings settings, ISftpClient client, bool ownsClient, IB3Logger? logger)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _ownsClient = ownsClient;
        _logger = logger ?? NullObservability.Instance;
    }

    /// <inheritdoc />
    public bool IsConnected => !_disposed && _client.IsConnected;

    /// <inheritdoc />
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (_client.IsConnected)
        {
            return;
        }

        await ExecuteAsync(
            string.Empty,
            token => _client.ConnectAsync(token),
            cancellationToken).ConfigureAwait(false);

        _logger.Debug("Connected to sftp://{Host}:{Port}", _settings.Host, _settings.Port > 0 ? _settings.Port : B3SftpConnectionFactory.DefaultSftpPort);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<B3RemoteEntry>> ListAsync(
        string remotePath,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var resolved = Resolve(remotePath);

        var files = await ExecuteAsync(
            remotePath,
            async token =>
            {
                var results = new List<ISftpFile>();
                await foreach (var file in _client.ListDirectoryAsync(resolved, token).ConfigureAwait(false))
                {
                    results.Add(file);
                }

                return results;
            },
            cancellationToken).ConfigureAwait(false);

        var entries = new List<B3RemoteEntry>(files.Count);
        foreach (var file in files)
        {
            var entry = MapEntry(
                file.Name,
                B3SftpPath.Combine(B3SftpPath.Normalise(remotePath), file.Name),
                file.IsDirectory,
                file.IsSymbolicLink,
                file.IsRegularFile ? file.Length : (long?)null,
                file.LastWriteTimeUtc);

            if (entry is not null)
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var resolved = Resolve(remotePath);

        try
        {
            return await ExecuteAsync(
                remotePath,
                token => _client.ExistsAsync(resolved, token),
                cancellationToken).ConfigureAwait(false);
        }
        catch (B3FileNotFoundException)
        {
            // Some servers answer a stat on a missing path with an error rather than a negative result.
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<Stream> OpenReadAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var resolved = Resolve(remotePath);

        _logger.Debug("Downloading sftp://{Host}/{RemotePath}", _settings.Host, resolved);

        return await ExecuteAsync(
            remotePath,
            async token => (Stream)await _client
                .OpenAsync(resolved, FileMode.Open, FileAccess.Read, token)
                .ConfigureAwait(false),
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (!_ownsClient)
        {
            return;
        }

        try
        {
            if (_client.IsConnected)
            {
                _client.Disconnect();
            }
        }
        catch (SshException)
        {
            // Disposal must not throw over a session that is already gone.
        }
        finally
        {
            _client.Dispose();
        }
    }

    /// <summary>
    /// Projects an SFTP directory entry onto the library's model, skipping the <c>.</c> and <c>..</c>
    /// self-references every SFTP listing includes.
    /// </summary>
    /// <returns>The entry, or <see langword="null"/> when the listing row carries no entry.</returns>
    internal static B3RemoteEntry? MapEntry(
        string name,
        string fullPath,
        bool isDirectory,
        bool isSymbolicLink,
        long? length,
        DateTime lastWriteTimeUtc)
    {
        if (string.IsNullOrWhiteSpace(name) ||
            string.Equals(name, ".", StringComparison.Ordinal) ||
            string.Equals(name, "..", StringComparison.Ordinal))
        {
            return null;
        }

        // A symbolic link is reported as a link first: whether it points at a file or a directory is a
        // question about the target, not about this entry.
        var kind = isSymbolicLink
            ? B3RemoteEntryKind.SymbolicLink
            : isDirectory
                ? B3RemoteEntryKind.Directory
                : B3RemoteEntryKind.File;

        DateTimeOffset? timestamp = lastWriteTimeUtc == default
            ? null
            : new DateTimeOffset(DateTime.SpecifyKind(lastWriteTimeUtc, DateTimeKind.Utc));

        return new B3RemoteEntry(
            name,
            fullPath,
            kind,
            kind == B3RemoteEntryKind.File ? length : null,
            timestamp);
    }

    /// <summary>Maps an SSH.NET failure onto the library's exception model.</summary>
    /// <remarks>
    /// The distinction that matters is "not published yet" versus "something went wrong": the first must
    /// not be retried inside a single operation, the second should be.
    /// </remarks>
    internal static Exception Translate(Exception exception, string remotePath) => exception switch
    {
        SftpPathNotFoundException => B3FileNotFoundException.ForPath(remotePath, exception),
        SftpPermissionDeniedException => new B3TransferException(
            $"Access to '{remotePath}' was denied by the SFTP server.", remotePath, exception),
        SshAuthenticationException => new B3TransferException(
            $"The SFTP server rejected the credentials: {exception.Message}", remotePath, exception),
        SshOperationTimeoutException => new B3TransferException(
            $"The SFTP operation on '{remotePath}' timed out.", remotePath, exception),
        SshConnectionException => new B3TransferException(
            $"The SFTP connection failed: {exception.Message}", remotePath, exception),
        SshException => new B3TransferException(
            $"The SFTP operation on '{remotePath}' failed: {exception.Message}", remotePath, exception),
        _ => exception,
    };

    private string Resolve(string remotePath) => "/" + B3SftpPath.Combine(_settings.RootPath, remotePath);

    private async Task<TResult> ExecuteAsync<TResult>(
        string remotePath,
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken)
    {
        try
        {
            return await operation(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw Translate(ex, remotePath);
        }
    }

    private async Task ExecuteAsync(
        string remotePath,
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken) =>
        await ExecuteAsync<bool>(
            remotePath,
            async token =>
            {
                await operation(token).ConfigureAwait(false);
                return true;
            },
            cancellationToken).ConfigureAwait(false);

    private static ISftpClient CreateSftpClient(B3TransferSettings settings)
    {
        var client = new SftpClient(B3SftpConnectionFactory.Create(settings))
        {
            OperationTimeout = settings.OperationTimeout,
        };

        var pinned = settings.TrustedHostKeyFingerprints;
        if (pinned is { Length: > 0 })
        {
            client.HostKeyReceived += (_, args) =>
                args.CanTrust = B3SftpHostKeyVerifier.IsTrusted(args.FingerPrintSHA256, pinned);
        }

        return client;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(B3SftpTransferClient));
        }
    }
}
