using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>Adapts a delegate into an <see cref="IB3FileParser{TRecord}"/>.</summary>
/// <typeparam name="TRecord">The record type produced.</typeparam>
/// <remarks>
/// The escape hatch for a layout none of the shipped engines handles — a nested archive, a binary format,
/// an XML payload — without forcing the consumer to declare a class.
/// </remarks>
public sealed class B3DelegateParser<TRecord> : IB3FileParser<TRecord>
{
    private readonly Func<Stream, B3ParseContext, CancellationToken, IAsyncEnumerable<TRecord>> _parse;

    /// <summary>Initialises a parser from a delegate.</summary>
    public B3DelegateParser(Func<Stream, B3ParseContext, CancellationToken, IAsyncEnumerable<TRecord>> parse) =>
        _parse = parse ?? throw new ArgumentNullException(nameof(parse));

    /// <inheritdoc />
    public IAsyncEnumerable<TRecord> ParseAsync(
        Stream content,
        B3ParseContext context,
        CancellationToken cancellationToken = default) => _parse(content, context, cancellationToken);
}
