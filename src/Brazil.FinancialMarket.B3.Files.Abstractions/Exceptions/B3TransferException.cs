using System;

namespace Brazil.FinancialMarket.B3.Files.Exceptions;

/// <summary>A transfer against the remote server failed.</summary>
/// <remarks>
/// Transports wrap their native failures in this type so that callers, and the retry policy, do not have to
/// know whether the underlying stack was FTP, SFTP or something else.
/// </remarks>
public class B3TransferException : B3FilesException
{
    /// <summary>Initialises a new instance.</summary>
    public B3TransferException()
    {
    }

    /// <summary>Initialises a new instance with a message.</summary>
    public B3TransferException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and an underlying cause.</summary>
    public B3TransferException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initialises a new instance describing a failure against a specific remote path.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="remotePath">The remote path the operation targeted.</param>
    /// <param name="innerException">The underlying cause.</param>
    public B3TransferException(string message, string? remotePath, Exception? innerException)
        : base(message, innerException) => RemotePath = remotePath;

    /// <summary>The remote path the failed operation targeted, when known.</summary>
    public string? RemotePath { get; }
}
