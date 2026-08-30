using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Exceptions;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// One data line of a delimited file, addressable by position or, when the file has a header row, by
/// column name.
/// </summary>
/// <remarks>
/// This is the generic landing type for any delimited feed the library has no dedicated record for yet.
/// Every accessor fails with a <see cref="B3ParseException"/> that names the file, the line and the field,
/// so a layout change on B3's side surfaces as a precise error rather than a format exception with no
/// context.
/// </remarks>
public sealed class B3DelimitedRecord
{
    private readonly IReadOnlyDictionary<string, int>? _columnIndex;
    private readonly string _remotePath;

    internal B3DelimitedRecord(
        IReadOnlyList<string> fields,
        int lineNumber,
        string rawLine,
        string remotePath,
        IReadOnlyDictionary<string, int>? columnIndex)
    {
        Fields = fields;
        LineNumber = lineNumber;
        RawLine = rawLine;
        _remotePath = remotePath;
        _columnIndex = columnIndex;
    }

    /// <summary>The fields of the line, in order.</summary>
    public IReadOnlyList<string> Fields { get; }

    /// <summary>The 1-based physical position of the line in the file.</summary>
    public int LineNumber { get; }

    /// <summary>The line exactly as it appeared in the file, before splitting.</summary>
    public string RawLine { get; }

    /// <summary>The number of fields on this line.</summary>
    public int FieldCount => Fields.Count;

    /// <summary>The column names, when the file had a header row; otherwise empty.</summary>
    public IReadOnlyList<string> Columns =>
        _columnIndex is null
            ? Array.Empty<string>()
            : _columnIndex.OrderBy(pair => pair.Value).Select(pair => pair.Key).ToArray();

    /// <summary>The field at <paramref name="index"/>.</summary>
    /// <exception cref="B3ParseException">The line has no field at that position.</exception>
    public string this[int index]
    {
        get
        {
            if (index < 0 || index >= Fields.Count)
            {
                throw Fail($"Field index {index} is out of range; the line has {Fields.Count} field(s)");
            }

            return Fields[index];
        }
    }

    /// <summary>The field in column <paramref name="column"/>.</summary>
    /// <exception cref="B3ParseException">The file had no header row, or no such column.</exception>
    public string this[string column] => this[IndexOf(column)];

    /// <summary>Attempts to read a field by column name.</summary>
    public bool TryGetValue(string column, out string value)
    {
        if (_columnIndex is not null &&
            column is not null &&
            _columnIndex.TryGetValue(column.Trim(), out var index) &&
            index < Fields.Count)
        {
            value = Fields[index];
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>The 0-based position of a named column.</summary>
    /// <exception cref="B3ParseException">The file had no header row, or no such column.</exception>
    public int IndexOf(string column)
    {
        if (column is null)
        {
            throw new ArgumentNullException(nameof(column));
        }

        if (_columnIndex is null)
        {
            throw Fail($"Cannot read column '{column}': the file was not parsed with a header row");
        }

        if (!_columnIndex.TryGetValue(column.Trim(), out var index))
        {
            throw Fail($"Unknown column '{column}'. Available columns: {string.Join(", ", Columns)}");
        }

        return index;
    }

    /// <summary>Reads a field as a 32-bit integer.</summary>
    /// <exception cref="B3ParseException">The field is not an integer.</exception>
    public int GetInt32(int index) => Convert(index, static (text, culture) => int.Parse(text, NumberStyles.Integer, culture), "an integer");

    /// <summary>Reads a named field as a 32-bit integer.</summary>
    public int GetInt32(string column) => GetInt32(IndexOf(column));

    /// <summary>Reads a field as a 64-bit integer.</summary>
    public long GetInt64(int index) => Convert(index, static (text, culture) => long.Parse(text, NumberStyles.Integer, culture), "an integer");

    /// <summary>Reads a named field as a 64-bit integer.</summary>
    public long GetInt64(string column) => GetInt64(IndexOf(column));

    /// <summary>
    /// Reads a field as a decimal, accepting both the invariant <c>1234.56</c> and the Brazilian
    /// <c>1.234,56</c> forms.
    /// </summary>
    /// <exception cref="B3ParseException">The field is not a number.</exception>
    public decimal GetDecimal(int index) =>
        Convert(index, static (text, _) => B3NumberFormat.ParseDecimal(text), "a decimal");

    /// <summary>Reads a named field as a decimal.</summary>
    public decimal GetDecimal(string column) => GetDecimal(IndexOf(column));

    /// <summary>
    /// Reads a field of digits as a decimal with <paramref name="decimalPlaces"/> implied decimal places,
    /// the convention B3/CETIP use for rates and prices (<c>01390000</c> with 5 places is <c>13.90000</c>).
    /// </summary>
    public decimal GetImpliedDecimal(int index, int decimalPlaces) =>
        Convert(index, (text, _) => B3NumberFormat.ParseImpliedDecimal(text, decimalPlaces), "an implied-decimal number");

    /// <summary>Reads a named field as an implied-decimal number.</summary>
    public decimal GetImpliedDecimal(string column, int decimalPlaces) =>
        GetImpliedDecimal(IndexOf(column), decimalPlaces);

    /// <summary>Reads a field as a date using an exact format, for example <c>ddMMyyyy</c>.</summary>
    /// <exception cref="B3ParseException">The field does not match <paramref name="format"/>.</exception>
    public TradeDate GetDate(int index, string format) => Convert(
        index,
        (text, culture) => TradeDate.FromDateTime(
            DateTime.ParseExact(text, format, culture, DateTimeStyles.None)),
        $"a date in format '{format}'");

    /// <summary>Reads a named field as a date using an exact format.</summary>
    public TradeDate GetDate(string column, string format) => GetDate(IndexOf(column), format);

    /// <summary>Whether a field is empty or all whitespace.</summary>
    public bool IsNullOrWhiteSpace(int index) => string.IsNullOrWhiteSpace(this[index]);

    private TValue Convert<TValue>(int index, Func<string, IFormatProvider, TValue> convert, string expectation)
    {
        var text = this[index];

        try
        {
            return convert(text, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            throw Fail($"Field {index} ('{text}') is not {expectation}", ex);
        }
    }

    private B3ParseException Fail(string message, Exception? inner = null) =>
        new B3ParseException(message, _remotePath, LineNumber, RawLine, inner);

    /// <inheritdoc />
    public override string ToString() => $"{LineNumber}: {RawLine}";
}
