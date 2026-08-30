using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Domain.MarketData;

namespace Brazil.FinancialMarket.B3.Files.Parsing;

/// <summary>
/// Factory methods for the shipped parsers. Registering a dataset is meant to read as one line, and this
/// is where that line comes from.
/// </summary>
public static class B3Parsers
{
    /// <summary>A parser producing generic delimited rows.</summary>
    public static IB3FileParser<B3DelimitedRecord> Delimited(B3TextFileOptions? options = null) =>
        new B3DelimitedFileParser(options ?? new B3TextFileOptions());

    /// <summary>A parser projecting each delimited row onto a domain record.</summary>
    /// <remarks>Returning <see langword="null"/> from <paramref name="project"/> drops the row.</remarks>
    public static IB3FileParser<TRecord> Delimited<TRecord>(
        Func<B3DelimitedRecord, TRecord?> project,
        B3TextFileOptions? options = null)
    {
        if (project is null)
        {
            throw new ArgumentNullException(nameof(project));
        }

        return Delimited<TRecord>((row, _) => project(row), options);
    }

    /// <summary>A parser projecting each delimited row, with access to the parse context.</summary>
    public static IB3FileParser<TRecord> Delimited<TRecord>(
        Func<B3DelimitedRecord, B3ParseContext, TRecord?> project,
        B3TextFileOptions? options = null) =>
        new B3ProjectingParser<B3DelimitedRecord, TRecord>(Delimited(options), project);

    /// <summary>A parser producing generic fixed-width rows.</summary>
    public static IB3FileParser<B3FixedWidthRecord> FixedWidth(
        B3FixedWidthLayout layout,
        B3TextFileOptions? options = null) => new B3FixedWidthFileParser(layout, options);

    /// <summary>A parser projecting each fixed-width row onto a domain record.</summary>
    public static IB3FileParser<TRecord> FixedWidth<TRecord>(
        B3FixedWidthLayout layout,
        Func<B3FixedWidthRecord, TRecord?> project,
        B3TextFileOptions? options = null)
    {
        if (project is null)
        {
            throw new ArgumentNullException(nameof(project));
        }

        return FixedWidth<TRecord>(layout, (row, _) => project(row), options);
    }

    /// <summary>A parser projecting each fixed-width row, with access to the parse context.</summary>
    public static IB3FileParser<TRecord> FixedWidth<TRecord>(
        B3FixedWidthLayout layout,
        Func<B3FixedWidthRecord, B3ParseContext, TRecord?> project,
        B3TextFileOptions? options = null) =>
        new B3ProjectingParser<B3FixedWidthRecord, TRecord>(FixedWidth(layout, options), project);

    /// <summary>A parser for a file holding exactly one value for the day.</summary>
    public static IB3FileParser<TRecord> SingleValue<TRecord>(
        Func<string, B3ParseContext, TRecord> convert,
        B3TextFileOptions? options = null) => new B3SingleValueParser<TRecord>(convert, options);

    /// <summary>A parser for a file holding exactly one value, ignoring the parse context.</summary>
    public static IB3FileParser<TRecord> SingleValue<TRecord>(
        Func<string, TRecord> convert,
        B3TextFileOptions? options = null)
    {
        if (convert is null)
        {
            throw new ArgumentNullException(nameof(convert));
        }

        return SingleValue((text, _) => convert(text), options);
    }

    /// <summary>
    /// A parser for a file holding one zero-padded integer with an implied decimal point, projected onto
    /// a <see cref="B3ScalarValue"/>.
    /// </summary>
    /// <param name="decimalPlaces">How many trailing digits are fractional.</param>
    /// <param name="options">The framing options, or null for the defaults.</param>
    public static IB3FileParser<B3ScalarValue> SingleImpliedDecimal(int decimalPlaces, B3TextFileOptions? options = null) =>
        SingleValue(
            (text, context) => new B3ScalarValue(
                context.Date,
                B3NumberFormat.ParseImpliedDecimal(text, decimalPlaces),
                text),
            options);

    /// <summary>Adapts an arbitrary reader delegate into a parser.</summary>
    public static IB3FileParser<TRecord> Create<TRecord>(
        Func<Stream, B3ParseContext, CancellationToken, IAsyncEnumerable<TRecord>> parse) =>
        new B3DelegateParser<TRecord>(parse);

    /// <summary>Projects an existing parser onto another record type.</summary>
    public static IB3FileParser<TRecord> Select<TSource, TRecord>(
        this IB3FileParser<TSource> parser,
        Func<TSource, TRecord?> project)
    {
        if (project is null)
        {
            throw new ArgumentNullException(nameof(project));
        }

        return new B3ProjectingParser<TSource, TRecord>(parser, (source, _) => project(source));
    }
}
