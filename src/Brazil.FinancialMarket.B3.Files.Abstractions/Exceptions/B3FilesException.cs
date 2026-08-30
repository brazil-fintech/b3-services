using System;

namespace Brazil.FinancialMarket.B3.Files.Exceptions;

/// <summary>
/// Base type for every failure raised by this library, so callers can catch the whole stack with one
/// <c>catch</c> without also swallowing unrelated exceptions.
/// </summary>
public class B3FilesException : Exception
{
    /// <summary>Initialises a new instance.</summary>
    public B3FilesException()
    {
    }

    /// <summary>Initialises a new instance with a message.</summary>
    public B3FilesException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and an underlying cause.</summary>
    public B3FilesException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
