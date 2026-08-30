using System;
using System.Globalization;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>One data line of a fixed-width file, addressable by the field names of its layout.</summary>
public sealed class B3FixedWidthRecord
{
    private readonly B3FixedWidthLayout _layout;
    private readonly string _remotePath;
    private readonly bool _trim;

    internal B3FixedWidthRecord(
        B3FixedWidthLayout layout,
        string rawLine,
        int lineNumber,
        string remotePath,
        bool trim)
    {
        _layout = layout;
        RawLine = rawLine;
        LineNumber = lineNumber;
        _remotePath = remotePath;
        _trim = trim;
    }

    /// <summary>The line exactly as it appeared in the file.</summary>
    public string RawLine { get; }

    /// <summary>The 1-based physical position of the line in the file.</summary>
    public int LineNumber { get; }

    /// <summary>The layout this record is read through.</summary>
    public B3FixedWidthLayout Layout => _layout;

    /// <summary>The raw text of a field.</summary>
    /// <exception cref="B3ParseException">The layout has no such field.</exception>
    public string this[string fieldName]
    {
        get
        {
            if (!_layout.TryGet(fieldName, out var field) || field is null)
            {
                throw Fail($"Unknown field '{fieldName}'. Available fields: {string.Join(", ", _layout.FieldNames)}");
            }

            var slice = RawLine.Substring(field.Offset, field.Length);
            return _trim ? slice.Trim() : slice;
        }
    }

    /// <summary>Whether a field is empty or all whitespace.</summary>
    public bool IsNullOrWhiteSpace(string fieldName) => string.IsNullOrWhiteSpace(this[fieldName]);

    /// <summary>Reads a field as a 32-bit integer.</summary>
    public int GetInt32(string fieldName) =>
        Convert(fieldName, static text => int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture), "an integer");

    /// <summary>Reads a field as a 64-bit integer.</summary>
    public long GetInt64(string fieldName) =>
        Convert(fieldName, static text => long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture), "an integer");

    /// <summary>Reads a field as a decimal in either the invariant or Brazilian form.</summary>
    public decimal GetDecimal(string fieldName) =>
        Convert(fieldName, static text => B3NumberFormat.ParseDecimal(text), "a decimal");

    /// <summary>Reads a field of digits carrying <paramref name="decimalPlaces"/> implied decimal places.</summary>
    public decimal GetImpliedDecimal(string fieldName, int decimalPlaces) =>
        Convert(fieldName, text => B3NumberFormat.ParseImpliedDecimal(text, decimalPlaces), "an implied-decimal number");

    /// <summary>Reads a field as a date using an exact format, for example <c>ddMMyyyy</c>.</summary>
    public TradeDate GetDate(string fieldName, string format) => Convert(
        fieldName,
        text => TradeDate.FromDateTime(DateTime.ParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.None)),
        $"a date in format '{format}'");

    private TValue Convert<TValue>(string fieldName, Func<string, TValue> convert, string expectation)
    {
        var text = this[fieldName];

        try
        {
            return convert(text);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            throw Fail($"Field '{fieldName}' ('{text}') is not {expectation}", ex);
        }
    }

    private B3ParseException Fail(string message, Exception? inner = null) =>
        new B3ParseException(message, _remotePath, LineNumber, RawLine, inner);

    /// <inheritdoc />
    public override string ToString() => $"{LineNumber}: {RawLine}";
}
