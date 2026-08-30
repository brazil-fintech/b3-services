using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Applies the framing rules in <see cref="B3TextFileOptions"/> to a raw stream, yielding only the lines
/// that carry data.
/// </summary>
/// <remarks>
/// <para>
/// This exists as its own type because every layout — delimited, fixed-width, single-value — shares the
/// same framing concerns (encoding, leading records, trailer records, comments, blank lines) and differs
/// only in how a data line is interpreted. Keeping framing here means a new layout is one small class.
/// </para>
/// <para>
/// Trailer suppression uses a bounded lookahead queue, so memory stays proportional to
/// <see cref="B3TextFileOptions.TrailerLines"/> rather than to file size.
/// </para>
/// </remarks>
public static class B3TextFileReader
{
    /// <summary>Reads the data lines of a stream, honouring the supplied framing options.</summary>
    /// <param name="content">The file content. The caller owns the stream.</param>
    /// <param name="context">Provenance for the file, including the fallback encoding.</param>
    /// <param name="options">The framing rules.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The data lines, with their physical line numbers.</returns>
    public static async IAsyncEnumerable<B3TextLine> ReadLinesAsync(
        Stream content,
        B3ParseContext context,
        B3TextFileOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (content is null)
        {
            throw new ArgumentNullException(nameof(content));
        }

        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        var encoding = options.Encoding ?? context.Encoding;

        // detectEncodingFromByteOrderMarks stays on so a UTF-8 BOM is honoured and never leaks into the
        // first field; leaveOpen keeps stream ownership with the caller.
        using var reader = new StreamReader(
            content,
            encoding,
            detectEncodingFromByteOrderMarks: true,
            bufferSize: 16 * 1024,
            leaveOpen: true);

        var lookahead = options.TrailerLines > 0 ? new Queue<B3TextLine>(options.TrailerLines + 1) : null;
        var physicalLine = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var text = await reader.ReadLineAsync().ConfigureAwait(false);
            if (text is null)
            {
                break;
            }

            physicalLine++;

            if (physicalLine <= options.SkipLeadingLines)
            {
                continue;
            }

            if (options.SkipBlankLines && string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (options.CommentPrefix is { Length: > 0 } prefix &&
                text.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var line = new B3TextLine(text, physicalLine);

            if (lookahead is null)
            {
                yield return line;
                continue;
            }

            // Hold back the last `TrailerLines` lines: a line is only known to be data once enough
            // lines have been read after it.
            lookahead.Enqueue(line);
            if (lookahead.Count > options.TrailerLines)
            {
                yield return lookahead.Dequeue();
            }
        }
    }
}
