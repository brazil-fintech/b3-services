using System;

namespace Brazil.FinancialMarket.B3.Files.Exceptions;

/// <summary>A published file did not match the layout the parser expected.</summary>
public sealed class B3ParseException : B3FilesException
{
    /// <summary>Initialises a new instance.</summary>
    public B3ParseException()
    {
    }

    /// <summary>Initialises a new instance with a message.</summary>
    public B3ParseException(string message)
        : base(message)
    {
    }

    /// <summary>Initialises a new instance with a message and an underlying cause.</summary>
    public B3ParseException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initialises a new instance pinpointing the offending line.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="remotePath">The file being parsed.</param>
    /// <param name="lineNumber">The 1-based line number, when the failure is line-scoped.</param>
    /// <param name="line">The offending line content, when available.</param>
    /// <param name="innerException">The underlying cause.</param>
    public B3ParseException(string message, string? remotePath, int? lineNumber, string? line, Exception? innerException = null)
        : base(BuildMessage(message, remotePath, lineNumber), innerException)
    {
        RemotePath = remotePath;
        LineNumber = lineNumber;
        Line = line;
    }

    /// <summary>The file being parsed, when known.</summary>
    public string? RemotePath { get; }

    /// <summary>The 1-based line number the failure occurred on, when known.</summary>
    public int? LineNumber { get; }

    /// <summary>The offending line content, when available.</summary>
    public string? Line { get; }

    private static string BuildMessage(string message, string? remotePath, int? lineNumber)
    {
        if (remotePath is null && lineNumber is null)
        {
            return message;
        }

        var where = remotePath is null
            ? $"line {lineNumber}"
            : lineNumber is null
                ? $"'{remotePath}'"
                : $"'{remotePath}' line {lineNumber}";

        return $"{message} (at {where})";
    }
}
