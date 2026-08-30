using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>Parses a fixed-width flat file into <see cref="B3FixedWidthRecord"/> rows.</summary>
/// <remarks>
/// Lines longer than the layout are accepted and the excess ignored, because published layouts often carry
/// reserved filler at the end of the record that a later revision fills in. Lines <em>shorter</em> than the
/// layout are rejected: that is a truncated download or a layout change, and reading past the end would
/// otherwise surface far from the cause.
/// </remarks>
public sealed class B3FixedWidthFileParser : IB3FileParser<B3FixedWidthRecord>
{
    private readonly B3FixedWidthLayout _layout;
    private readonly B3TextFileOptions _options;

    /// <summary>Initialises a parser for a layout.</summary>
    /// <param name="layout">The positional layout of the file.</param>
    /// <param name="options">The framing options, or null for the defaults.</param>
    public B3FixedWidthFileParser(B3FixedWidthLayout layout, B3TextFileOptions? options = null)
    {
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _options = (options ?? new B3TextFileOptions()).Clone();
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<B3FixedWidthRecord> ParseAsync(
        Stream content,
        B3ParseContext context,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        await foreach (var line in B3TextFileReader
                           .ReadLinesAsync(content, context, _options, cancellationToken)
                           .ConfigureAwait(false))
        {
            if (line.Text.Length < _layout.RecordLength)
            {
                throw new B3ParseException(
                    $"Expected a record of at least {_layout.RecordLength} character(s) but the line is {line.Text.Length}",
                    context.RemotePath,
                    line.LineNumber,
                    line.Text);
            }

            yield return new B3FixedWidthRecord(
                _layout,
                line.Text,
                line.LineNumber,
                context.RemotePath,
                _options.TrimFields);
        }
    }
}
