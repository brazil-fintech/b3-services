using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Parses a delimited flat file into <see cref="B3DelimitedRecord"/> rows.
/// </summary>
/// <remarks>
/// This is the general-purpose parser: it is what a consumer registers for a B3/CETIP feed that this
/// library has no dedicated record type for, and what a dedicated parser is usually built on top of.
/// It performs no quote handling, because the published feeds are machine-generated fixed layouts that do
/// not quote fields; a feed that needs RFC 4180 semantics wants its own parser.
/// </remarks>
public sealed class B3DelimitedFileParser : IB3FileParser<B3DelimitedRecord>
{
    private readonly B3TextFileOptions _options;

    /// <summary>Initialises a parser with the default CETIP framing (semicolon-delimited, no header).</summary>
    public B3DelimitedFileParser()
        : this(new B3TextFileOptions())
    {
    }

    /// <summary>Initialises a parser with explicit framing options.</summary>
    public B3DelimitedFileParser(B3TextFileOptions options)
    {
        _options = (options ?? throw new ArgumentNullException(nameof(options))).Clone();
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<B3DelimitedRecord> ParseAsync(
        Stream content,
        B3ParseContext context,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        Dictionary<string, int>? columnIndex = null;
        var headerPending = _options.HasHeaderRow;

        await foreach (var line in B3TextFileReader
                           .ReadLinesAsync(content, context, _options, cancellationToken)
                           .ConfigureAwait(false))
        {
            var fields = Split(line.Text);

            if (headerPending)
            {
                columnIndex = BuildColumnIndex(fields, context, line);
                headerPending = false;
                continue;
            }

            if (_options.MinimumFieldCount > 0 && fields.Length < _options.MinimumFieldCount)
            {
                throw new B3ParseException(
                    $"Expected at least {_options.MinimumFieldCount} field(s) but found {fields.Length}",
                    context.RemotePath,
                    line.LineNumber,
                    line.Text);
            }

            yield return new B3DelimitedRecord(fields, line.LineNumber, line.Text, context.RemotePath, columnIndex);
        }
    }

    private string[] Split(string text)
    {
        var fields = text.Split(_options.Delimiter);

        if (_options.TrimFields)
        {
            for (var i = 0; i < fields.Length; i++)
            {
                fields[i] = fields[i].Trim();
            }
        }

        return fields;
    }

    private static Dictionary<string, int> BuildColumnIndex(string[] headerFields, B3ParseContext context, B3TextLine line)
    {
        // Column names are matched case-insensitively and trimmed: the published headers are inconsistent
        // about padding and casing between feeds, and a caller should not have to care.
        var index = new Dictionary<string, int>(headerFields.Length, StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < headerFields.Length; i++)
        {
            var name = headerFields[i].Trim();
            if (name.Length == 0)
            {
                continue;
            }

            if (index.ContainsKey(name))
            {
                throw new B3ParseException(
                    $"The header row declares column '{name}' more than once",
                    context.RemotePath,
                    line.LineNumber,
                    line.Text);
            }

            index[name] = i;
        }

        return index;
    }
}
