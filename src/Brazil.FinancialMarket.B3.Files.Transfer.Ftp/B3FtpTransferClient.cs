using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;
using Brazil.FinancialMarket.B3.Files.Observability;
using Brazil.FinancialMarket.B3.Files.Transfer;

namespace Brazil.FinancialMarket.B3.Files.Transfer.Ftp;

/// <summary>
/// An <see cref="IB3FileTransferClient"/> speaking FTP (and FTPS) over the BCL FTP client.
/// </summary>
/// <remarks>
/// <para>
/// The BCL FTP client is request-scoped rather than session-scoped: each operation opens its own control
/// connection. <see cref="ConnectAsync"/> therefore validates credentials with a cheap directory query
/// instead of holding a socket, which is what a caller means by "connect" and gives a clear failure at the
/// start of an operation rather than half-way through.
/// </para>
/// <para>
/// This type is not thread-safe and is meant to be created per operation by
/// <see cref="B3FtpTransferClientFactory"/>.
/// </para>
/// </remarks>
public sealed class B3FtpTransferClient : IB3FileTransferClient
{
    private readonly B3TransferSettings _settings;
    private readonly IB3Logger _logger;
    private readonly NetworkCredential _credential;
    private bool _disposed;

    /// <summary>Initialises a client.</summary>
    /// <param name="settings">The connection settings.</param>
    /// <param name="logger">The logging port, or null to discard logs.</param>
    public B3FtpTransferClient(B3TransferSettings settings, IB3Logger? logger = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.Validate();
        _logger = logger ?? NullObservability.Instance;
        _credential = new NetworkCredential(_settings.UserName, _settings.Password ?? string.Empty);
    }

    /// <inheritdoc />
    public bool IsConnected { get; private set; }

    /// <inheritdoc />
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (IsConnected)
        {
            return;
        }

        // PWD is the cheapest request that still proves the host resolves, the port answers and the
        // credentials are accepted.
        await ExecuteAsync(
            string.Empty,
            WebRequestMethods.Ftp.PrintWorkingDirectory,
            static (_, _) => Task.FromResult(true),
            cancellationToken).ConfigureAwait(false);

        IsConnected = true;
        _logger.Debug("Connected to ftp://{Host}:{Port}", _settings.Host, EffectivePort);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<B3RemoteEntry>> ListAsync(
        string remotePath,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        var listing = await ExecuteAsync(
            remotePath,
            WebRequestMethods.Ftp.ListDirectoryDetails,
            static async (response, token) =>
            {
                using var stream = response.GetResponseStream()
                    ?? throw new B3TransferException("The server returned no listing content.");
                using var reader = new StreamReader(stream);
                return await reader.ReadToEndAsync().ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return B3FtpListingParser.Parse(listing, B3FtpPath.Normalise(remotePath));
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        try
        {
            await ExecuteAsync(
                remotePath,
                WebRequestMethods.Ftp.GetFileSize,
                static (_, _) => Task.FromResult(true),
                cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (B3FileNotFoundException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<Stream> OpenReadAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        // The response must stay alive for as long as the caller reads, so ownership of both is handed over
        // in a wrapper rather than being disposed here.
        var request = CreateRequest(remotePath, WebRequestMethods.Ftp.DownloadFile);
        FtpWebResponse? response = null;

        try
        {
            response = (FtpWebResponse)await GetResponseAsync(request, remotePath, cancellationToken).ConfigureAwait(false);
            var stream = response.GetResponseStream()
                ?? throw new B3TransferException("The server returned no content.", remotePath, null);

            _logger.Debug("Downloading ftp://{Host}/{RemotePath}", _settings.Host, remotePath);
            return new FtpResponseStream(stream, response);
        }
        catch
        {
            response?.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        IsConnected = false;
    }

    private int EffectivePort => _settings.Port > 0 ? _settings.Port : 21;

    private FtpWebRequest CreateRequest(string remotePath, string method)
    {
        var uri = B3FtpPath.BuildUri(_settings.Host, _settings.Port, _settings.RootPath, remotePath);

#pragma warning disable SYSLIB0014 // FtpWebRequest is obsolete but remains the only FTP client in the BCL;
        // taking a third-party dependency in a transport package would defeat the point of shipping one
        // with no dependencies. Consumers who want FluentFTP can implement IB3FileTransferClient over it.
        var request = (FtpWebRequest)WebRequest.Create(uri);
#pragma warning restore SYSLIB0014

        request.Method = method;
        request.Credentials = _credential;
        request.UsePassive = _settings.UsePassiveMode;
        request.EnableSsl = _settings.UseSsl;
        request.UseBinary = true;
        request.KeepAlive = false;
        request.Timeout = ToMilliseconds(_settings.ConnectTimeout);
        request.ReadWriteTimeout = ToMilliseconds(_settings.OperationTimeout);

        return request;
    }

    private static int ToMilliseconds(TimeSpan value)
    {
        var total = value.TotalMilliseconds;
        return total >= int.MaxValue ? Timeout.Infinite : (int)total;
    }

    private async Task<TResult> ExecuteAsync<TResult>(
        string remotePath,
        string method,
        Func<FtpWebResponse, CancellationToken, Task<TResult>> read,
        CancellationToken cancellationToken)
    {
        var request = CreateRequest(remotePath, method);
        using var response = (FtpWebResponse)await GetResponseAsync(request, remotePath, cancellationToken)
            .ConfigureAwait(false);

        return await read(response, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<WebResponse> GetResponseAsync(
        FtpWebRequest request,
        string remotePath,
        CancellationToken cancellationToken)
    {
        // FtpWebRequest predates cancellation tokens; aborting the request is the only way to unblock it.
        using var registration = cancellationToken.Register(static state => ((FtpWebRequest)state!).Abort(), request);

        try
        {
            return await request.GetResponseAsync().ConfigureAwait(false);
        }
        catch (WebException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw Translate(ex, remotePath);
        }
    }

    /// <summary>
    /// Maps an FTP-level failure onto the library's exception model, so callers and the retry policy do not
    /// have to know about status codes.
    /// </summary>
    internal static B3TransferException Translate(WebException exception, string remotePath) =>
        exception.Response is FtpWebResponse response
            ? TranslateStatus(response.StatusCode, response.StatusDescription, remotePath, exception)
            : new B3TransferException(
                $"The FTP operation on '{remotePath}' failed: {exception.Message}",
                remotePath,
                exception);

    /// <summary>Maps an FTP status code onto the library's exception model.</summary>
    /// <remarks>
    /// Kept as a pure function over the status code so the mapping — which decides whether the retry policy
    /// spins on a failure — is testable without a live server.
    /// </remarks>
    internal static B3TransferException TranslateStatus(
        FtpStatusCode status,
        string? description,
        string remotePath,
        Exception? inner)
    {
        switch (status)
        {
            case FtpStatusCode.ActionNotTakenFileUnavailable:
            case FtpStatusCode.ActionNotTakenFileUnavailableOrBusy:
                // 550 covers both "no such file" and "permission denied"; FTP does not distinguish them,
                // and for a read-only public feed the former is the meaningful reading. Mapping it to a
                // not-found also keeps the retry policy from spinning on a file that is simply not
                // published yet.
                return B3FileNotFoundException.ForPath(remotePath, inner);

            case FtpStatusCode.NotLoggedIn:
            case FtpStatusCode.AccountNeeded:
                return new B3TransferException(
                    $"The FTP server rejected the credentials ({status}).",
                    remotePath,
                    inner);

            default:
                return new B3TransferException(
                    $"The FTP operation on '{remotePath}' failed with {status}: {description?.Trim()}",
                    remotePath,
                    inner);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(B3FtpTransferClient));
        }
    }

    /// <summary>Keeps the FTP response alive for the lifetime of the stream the caller reads.</summary>
    private sealed class FtpResponseStream : Stream
    {
        private readonly Stream _inner;
        private readonly FtpWebResponse _response;

        public FtpResponseStream(Stream inner, FtpWebResponse response)
        {
            _inner = inner;
            _response = response;
        }

        public override bool CanRead => _inner.CanRead;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            _inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
                _response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
