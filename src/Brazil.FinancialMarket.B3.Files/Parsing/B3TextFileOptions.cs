using System;
using System.Text;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// How to read a published flat file: framing, encoding and the header/trailer records that B3/CETIP
/// layouts routinely wrap the payload in.
/// </summary>
public sealed class B3TextFileOptions
{
    private int _skipLeadingLines;
    private int _trailerLines;
    private int _minimumFieldCount;

    /// <summary>The field separator for delimited files. Defaults to <c>;</c>, the CETIP convention.</summary>
    public char Delimiter { get; set; } = ';';

    /// <summary>
    /// The text encoding. When null, the encoding from the parse context is used, which itself defaults to
    /// Latin-1.
    /// </summary>
    public Encoding? Encoding { get; set; }

    /// <summary>
    /// Physical lines to discard before parsing begins — the file's header records.
    /// </summary>
    public int SkipLeadingLines
    {
        get => _skipLeadingLines;
        set => _skipLeadingLines = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must not be negative.");
    }

    /// <summary>
    /// Whether the first line that survives <see cref="SkipLeadingLines"/> names the columns, enabling
    /// access by column name.
    /// </summary>
    public bool HasHeaderRow { get; set; }

    /// <summary>
    /// Physical lines to discard at the end of the file — the file's trailer or checksum records.
    /// </summary>
    /// <remarks>
    /// Honouring this while still streaming costs a lookahead buffer of this many lines, which is why it is
    /// opt-in rather than a guess.
    /// </remarks>
    public int TrailerLines
    {
        get => _trailerLines;
        set => _trailerLines = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must not be negative.");
    }

    /// <summary>A line prefix marking a comment to skip. Null (the default) disables comment handling.</summary>
    public string? CommentPrefix { get; set; }

    /// <summary>Whether to drop lines that are empty or all whitespace. Defaults to <see langword="true"/>.</summary>
    public bool SkipBlankLines { get; set; } = true;

    /// <summary>Whether to trim surrounding whitespace from each field. Defaults to <see langword="true"/>.</summary>
    public bool TrimFields { get; set; } = true;

    /// <summary>
    /// The minimum number of fields a data line must have. <c>0</c> (the default) disables the check.
    /// </summary>
    /// <remarks>
    /// Setting this turns a silently truncated download into a <see cref="Exceptions.B3ParseException"/>
    /// naming the offending line, rather than a downstream index-out-of-range far from the cause.
    /// </remarks>
    public int MinimumFieldCount
    {
        get => _minimumFieldCount;
        set => _minimumFieldCount = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Must not be negative.");
    }

    /// <summary>Creates a copy, so a shared options instance can be adjusted per registration safely.</summary>
    public B3TextFileOptions Clone() => new B3TextFileOptions
    {
        Delimiter = Delimiter,
        Encoding = Encoding,
        SkipLeadingLines = SkipLeadingLines,
        HasHeaderRow = HasHeaderRow,
        TrailerLines = TrailerLines,
        CommentPrefix = CommentPrefix,
        SkipBlankLines = SkipBlankLines,
        TrimFields = TrimFields,
        MinimumFieldCount = MinimumFieldCount,
    };
}
