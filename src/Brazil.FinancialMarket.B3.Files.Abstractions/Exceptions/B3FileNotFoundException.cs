using System;

namespace Brazil.FinancialMarket.B3.Files.Exceptions;

/// <summary>
/// The remote server does not have the requested file.
/// </summary>
/// <remarks>
/// This is a distinct type because it is routine rather than exceptional: B3 publish each file some time
/// after the close, so an absent file usually means "not published yet", and callers commonly want to
/// retry later instead of failing. It is deliberately <em>not</em> treated as transient by the default
/// retry policy — retrying within one operation would not help.
/// </remarks>
public sealed class B3FileNotFoundException : B3TransferException
{
    /// <summary>Initialises a new instance.</summary>
    public B3FileNotFoundException()
    {
    }

    /// <summary>Initialises a new instance with a message.</summary>
    public B3FileNotFoundException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and an underlying cause.</summary>
    public B3FileNotFoundException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initialises a new instance for a specific remote path.</summary>
    public B3FileNotFoundException(string message, string? remotePath, Exception? innerException = null)
        : base(message, remotePath, innerException)
    {
    }

    /// <summary>Creates an exception describing an absent remote path.</summary>
    public static B3FileNotFoundException ForPath(string remotePath, Exception? innerException = null) =>
        new B3FileNotFoundException($"The remote file '{remotePath}' was not found.", remotePath, innerException);
}
