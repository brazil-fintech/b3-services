using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Parses a file that holds exactly one value for the day.
/// </summary>
/// <typeparam name="TRecord">The record type produced.</typeparam>
/// <remarks>
/// Several of the most-used CETIP files (the average CDI rate, the DI index) are a single line of digits.
/// Treating "more than one data line" as an error rather than silently taking the first is deliberate: it
/// is the signal that the feed's layout has changed under you.
/// </remarks>
public sealed class B3SingleValueParser<TRecord> : IB3FileParser<TRecord>
{
    private readonly Func<string, B3ParseContext, TRecord> _convert;
    private readonly B3TextFileOptions _options;

    /// <summary>Initialises a parser.</summary>
    /// <param name="convert">Turns the single line of text into a record.</param>
    /// <param name="options">The framing options, or null for the defaults.</param>
    public B3SingleValueParser(Func<string, B3ParseContext, TRecord> convert, B3TextFileOptions? options = null)
    {
        _convert = convert ?? throw new ArgumentNullException(nameof(convert));
        _options = (options ?? new B3TextFileOptions()).Clone();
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

        var produced = false;

        await foreach (var line in B3TextFileReader
                           .ReadLinesAsync(content, context, _options, cancellationToken)
                           .ConfigureAwait(false))
        {
            if (produced)
            {
                throw new B3ParseException(
                    "Expected a single-value file but found more than one data line",
                    context.RemotePath,
                    line.LineNumber,
                    line.Text);
            }

            var text = _options.TrimFields ? line.Text.Trim() : line.Text;

            TRecord record;
            try
            {
                record = _convert(text, context);
            }
            catch (B3ParseException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new B3ParseException(
                    $"Could not convert '{text}' into {typeof(TRecord).Name}",
                    context.RemotePath,
                    line.LineNumber,
                    line.Text,
                    ex);
            }

            produced = true;
            yield return record;
        }
    }
}
