using System;
using System.Text;
using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Everything a parser is told about the file it is reading, beyond the bytes themselves.
/// </summary>
/// <remarks>
/// Passing a context object instead of widening the parser signature keeps
/// <see cref="IB3FileParser{TRecord}"/> stable as new provenance is added, and gives parsers the detail
/// they need to raise a diagnosable <see cref="Exceptions.B3ParseException"/>.
/// </remarks>
public sealed class B3ParseContext
{
    /// <summary>Initialises a new context.</summary>
    /// <param name="dataset">The dataset being read.</param>
    /// <param name="date">The reference date the file was requested for.</param>
    /// <param name="remotePath">The remote path the content came from.</param>
    /// <param name="encoding">The text encoding of the file. Defaults to <see cref="B3Encodings.Latin1"/>.</param>
    public B3ParseContext(B3Dataset dataset, TradeDate date, string remotePath, Encoding? encoding = null)
    {
        Dataset = dataset ?? throw new ArgumentNullException(nameof(dataset));
        Date = date;
        RemotePath = remotePath ?? throw new ArgumentNullException(nameof(remotePath));
        Encoding = encoding ?? B3Encodings.Latin1;
    }

    /// <summary>The dataset being read.</summary>
    public B3Dataset Dataset { get; }

    /// <summary>The reference date the file was requested for.</summary>
    public TradeDate Date { get; }

    /// <summary>The remote path the content came from.</summary>
    public string RemotePath { get; }

    /// <summary>The text encoding of the file.</summary>
    public Encoding Encoding { get; }
}
