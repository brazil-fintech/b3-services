using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Turns the bytes of one published file into a stream of records.
/// </summary>
/// <typeparam name="TRecord">The record type produced.</typeparam>
/// <remarks>
/// <para>
/// Parsers are the extension point for new file layouts. They are pure with respect to the network: they
/// receive an already-open stream and never know where it came from, which makes them trivial to test
/// against a <see cref="MemoryStream"/> holding a captured sample.
/// </para>
/// <para>
/// Returning <see cref="IAsyncEnumerable{T}"/> rather than a list keeps memory flat for the large daily
/// position files, which run to hundreds of megabytes.
/// </para>
/// </remarks>
public interface IB3FileParser<out TRecord>
{
    /// <summary>Parses the file.</summary>
    /// <param name="content">The file content. The caller owns the stream and disposes it.</param>
    /// <param name="context">Provenance for the file being read.</param>
    /// <param name="cancellationToken">Cancels the parse.</param>
    /// <returns>The records, in file order.</returns>
    /// <exception cref="Exceptions.B3ParseException">The content did not match the expected layout.</exception>
    IAsyncEnumerable<TRecord> ParseAsync(Stream content, B3ParseContext context, CancellationToken cancellationToken = default);
}
