using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Adapts a parser that produces one shape into one that produces another, optionally dropping rows.
/// </summary>
/// <typeparam name="TSource">The shape the inner parser produces, typically a generic row.</typeparam>
/// <typeparam name="TRecord">The domain record produced.</typeparam>
/// <remarks>
/// <para>
/// This is what keeps the layout engines (delimited, fixed-width) free of domain knowledge while still
/// letting a consumer register a dataset that yields their own record type. It composes rather than
/// inherits, so a projection can sit on top of any present or future parser.
/// </para>
/// <para>
/// A projection returning <see langword="null"/> drops the row, which covers the filler and continuation
/// records that some layouts interleave with data.
/// </para>
/// </remarks>
public sealed class B3ProjectingParser<TSource, TRecord> : IB3FileParser<TRecord>
{
    private readonly IB3FileParser<TSource> _inner;
    private readonly Func<TSource, B3ParseContext, TRecord?> _project;

    /// <summary>Initialises a projecting parser.</summary>
    /// <param name="inner">The parser producing the source shape.</param>
    /// <param name="project">The projection. Returning <see langword="null"/> drops the row.</param>
    public B3ProjectingParser(IB3FileParser<TSource> inner, Func<TSource, B3ParseContext, TRecord?> project)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _project = project ?? throw new ArgumentNullException(nameof(project));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TRecord> ParseAsync(
        Stream content,
        B3ParseContext context,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        await foreach (var source in _inner
                           .ParseAsync(content, context, cancellationToken)
                           .ConfigureAwait(false))
        {
            TRecord? projected;
            try
            {
                projected = _project(source, context);
            }
            catch (B3ParseException)
            {
                // The row accessors already produce a fully located error; re-wrapping would only bury it.
                throw;
            }
            catch (Exception ex)
            {
                throw new B3ParseException(
                    $"Projection to {typeof(TRecord).Name} failed",
                    context.RemotePath,
                    LineNumberOf(source),
                    source?.ToString(),
                    ex);
            }

            if (projected is not null)
            {
                yield return projected;
            }
        }
    }

    private static int? LineNumberOf(TSource source) => source switch
    {
        B3DelimitedRecord delimited => delimited.LineNumber,
        B3FixedWidthRecord fixedWidth => fixedWidth.LineNumber,
        _ => null,
    };
}
