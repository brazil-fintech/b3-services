using System;

namespace Brazil.FinancialMarket.B3.Files.Observability;

/// <summary>Convenience overloads over <see cref="IB3Logger"/>.</summary>
/// <remarks>
/// Keeping these as extension methods means an implementer only has to write two members, while callers
/// still get a comfortable API. Each overload short-circuits on <see cref="IB3Logger.IsEnabled"/> so the
/// <c>params</c> array is never allocated for a disabled level.
/// </remarks>
public static class B3LoggerExtensions
{
    /// <summary>Writes a <see cref="B3LogLevel.Verbose"/> record.</summary>
    public static void Verbose(this IB3Logger logger, string messageTemplate, params object?[] args) =>
        Write(logger, B3LogLevel.Verbose, null, messageTemplate, args);

    /// <summary>Writes a <see cref="B3LogLevel.Debug"/> record.</summary>
    public static void Debug(this IB3Logger logger, string messageTemplate, params object?[] args) =>
        Write(logger, B3LogLevel.Debug, null, messageTemplate, args);

    /// <summary>Writes an <see cref="B3LogLevel.Information"/> record.</summary>
    public static void Information(this IB3Logger logger, string messageTemplate, params object?[] args) =>
        Write(logger, B3LogLevel.Information, null, messageTemplate, args);

    /// <summary>Writes a <see cref="B3LogLevel.Warning"/> record.</summary>
    public static void Warning(this IB3Logger logger, string messageTemplate, params object?[] args) =>
        Write(logger, B3LogLevel.Warning, null, messageTemplate, args);

    /// <summary>Writes a <see cref="B3LogLevel.Warning"/> record carrying an exception.</summary>
    public static void Warning(this IB3Logger logger, Exception? exception, string messageTemplate, params object?[] args) =>
        Write(logger, B3LogLevel.Warning, exception, messageTemplate, args);

    /// <summary>Writes an <see cref="B3LogLevel.Error"/> record.</summary>
    public static void Error(this IB3Logger logger, Exception? exception, string messageTemplate, params object?[] args) =>
        Write(logger, B3LogLevel.Error, exception, messageTemplate, args);

    private static void Write(IB3Logger logger, B3LogLevel level, Exception? exception, string messageTemplate, object?[] args)
    {
        if (logger is null)
        {
            throw new ArgumentNullException(nameof(logger));
        }

        if (logger.IsEnabled(level))
        {
            logger.Log(level, exception, messageTemplate, args);
        }
    }
}
