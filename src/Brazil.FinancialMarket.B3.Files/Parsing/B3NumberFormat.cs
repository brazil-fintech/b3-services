using System;
using System.Globalization;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Number conventions found across the B3/CETIP published files.
/// </summary>
/// <remarks>
/// The published feeds are not internally consistent: some carry Brazilian-formatted decimals
/// (<c>1.234,56</c>), others carry invariant ones, and the oldest carry zero-padded integers with an
/// implied decimal point. Centralising the conversions here keeps that mess in one tested place instead of
/// spread across every parser.
/// </remarks>
public static class B3NumberFormat
{
    /// <summary>
    /// Parses a decimal written in either the invariant (<c>1234.56</c>) or Brazilian (<c>1.234,56</c>) form.
    /// </summary>
    /// <exception cref="FormatException">The text is not a number in either form.</exception>
    public static decimal ParseDecimal(string? text)
    {
        if (!TryParseDecimal(text, out var value))
        {
            throw new FormatException($"'{text}' is not a valid decimal number.");
        }

        return value;
    }

    /// <summary>Attempts to parse a decimal written in either the invariant or Brazilian form.</summary>
    public static bool TryParseDecimal(string? text, out decimal value)
    {
        value = 0m;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text!.Trim();
        var lastDot = trimmed.LastIndexOf('.');
        var lastComma = trimmed.LastIndexOf(',');

        string normalised;
        if (lastDot >= 0 && lastComma >= 0)
        {
            // Both separators present: whichever comes last is the decimal point, the other groups digits.
            normalised = lastComma > lastDot
                ? trimmed.Replace(".", string.Empty).Replace(',', '.')
                : trimmed.Replace(",", string.Empty);
        }
        else if (lastComma >= 0)
        {
            // Only a comma: the Brazilian decimal separator.
            normalised = trimmed.Replace(',', '.');
        }
        else
        {
            // Only a dot, or no separator at all: already invariant.
            normalised = trimmed;
        }

        return decimal.TryParse(
            normalised,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
    }

    /// <summary>
    /// Parses a run of digits carrying an implied decimal point, the convention used by the older CETIP
    /// rate and index files: <c>ParseImpliedDecimal("01390000", 5)</c> is <c>13.90000</c>.
    /// </summary>
    /// <param name="text">The digits, optionally signed and surrounded by whitespace.</param>
    /// <param name="decimalPlaces">How many of the trailing digits are fractional.</param>
    /// <exception cref="FormatException">The text contains anything but an optional sign and digits.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimalPlaces"/> is negative.</exception>
    public static decimal ParseImpliedDecimal(string? text, int decimalPlaces)
    {
        if (decimalPlaces < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(decimalPlaces), decimalPlaces, "Must not be negative.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException("An implied-decimal value must not be blank.");
        }

        var trimmed = text!.Trim();
        var start = trimmed.Length > 0 && (trimmed[0] == '+' || trimmed[0] == '-') ? 1 : 0;

        if (start >= trimmed.Length)
        {
            throw new FormatException($"'{text}' is not a valid implied-decimal value.");
        }

        for (var i = start; i < trimmed.Length; i++)
        {
            if (!char.IsDigit(trimmed[i]))
            {
                throw new FormatException(
                    $"'{text}' is not a valid implied-decimal value: only digits and an optional leading sign are allowed.");
            }
        }

        if (!decimal.TryParse(trimmed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var scaled))
        {
            throw new FormatException($"'{text}' is out of range for a decimal.");
        }

        if (decimalPlaces == 0)
        {
            return scaled;
        }

        // Dividing by a decimal power of ten keeps the exact base-10 scale, which matters because these
        // values feed interest accruals where a binary rounding error compounds.
        return scaled / Pow10(decimalPlaces);
    }

    private static decimal Pow10(int exponent)
    {
        var result = 1m;
        for (var i = 0; i < exponent; i++)
        {
            result *= 10m;
        }

        return result;
    }
}
