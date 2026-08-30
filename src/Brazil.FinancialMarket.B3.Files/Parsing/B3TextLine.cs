namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>One physical line of a published file, with the position it came from.</summary>
/// <remarks>
/// Carrying the line number alongside the text is what lets a parse failure name the offending line, which
/// is the difference between a five-minute and a five-hour diagnosis on a 400&#160;MB position file.
/// </remarks>
public readonly struct B3TextLine
{
    /// <summary>Initialises a new line.</summary>
    /// <param name="text">The line content, without its terminator.</param>
    /// <param name="lineNumber">The 1-based physical position of the line in the file.</param>
    public B3TextLine(string text, int lineNumber)
    {
        Text = text;
        LineNumber = lineNumber;
    }

    /// <summary>The line content, without its terminator.</summary>
    public string Text { get; }

    /// <summary>The 1-based physical position of the line in the file.</summary>
    public int LineNumber { get; }

    /// <inheritdoc />
    public override string ToString() => $"{LineNumber}: {Text}";
}
