using Brazil.FinancialMarket.B3.Files.Domain;
using Brazil.FinancialMarket.B3.Files.Domain.MarketData;
using Brazil.FinancialMarket.B3.Files.Parsing;

namespace Brazil.FinancialMarket.B3.Files.Catalog;

/// <summary>
/// Dataset keys for the B3/CETIP public distribution that this library ships parsers for.
/// </summary>
/// <remarks>
/// <para>
/// These are the stable symbols consumer code should reference. The path and parser behind each one live
/// in <see cref="B3PublicCatalog"/> and can be repointed per environment without touching call sites.
/// </para>
/// <para>
/// The distribution carries far more files than there are keys here. Anything without a key is still
/// reachable: register your own dataset with <see cref="B3FileCatalogBuilder"/>, or read the bytes
/// directly with <see cref="IB3FilesClient.OpenRawAsync"/>.
/// </para>
/// </remarks>
public static class B3PublicDatasets
{
    /// <summary>
    /// The average CDI rate for the business day, published as an annualised percentage.
    /// </summary>
    public static B3Dataset<CdiAverageRate> CdiAverageRate { get; } =
        new B3Dataset<CdiAverageRate>("cetip.cdi.average-rate");

    /// <summary>The DI index for the business day.</summary>
    public static B3Dataset<DiIndex> DiIndex { get; } = new B3Dataset<DiIndex>("cetip.di.index");

    /// <summary>
    /// The raw single value of the average CDI file, kept unscaled alongside its original digits.
    /// </summary>
    /// <remarks>
    /// Use this when you need to reconcile against the published bytes, or when the scaling convention
    /// configured for <see cref="CdiAverageRate"/> is under review.
    /// </remarks>
    public static B3Dataset<B3ScalarValue> CdiAverageRateRaw { get; } =
        new B3Dataset<B3ScalarValue>("cetip.cdi.average-rate.raw");
}

/// <summary>
/// The default registrations for <see cref="B3PublicDatasets"/>: where each file lives and how it is read.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Verify these against your own environment before relying on them.</strong> The public
/// distribution is not published under a versioned contract: directory names, file names and numeric
/// scaling have all changed over the years, and B3 do not announce changes. Everything here is expressed
/// as data — a path template and a scale — precisely so that a change is a one-line
/// <see cref="B3FileCatalogBuilder.Replace{TRecord}"/> in your composition root rather than a wait for a
/// new release of this package.
/// </para>
/// <para>
/// The values are also constants you can read: <see cref="CdiRateDecimalPlaces"/> and
/// <see cref="DiIndexDecimalPlaces"/> state the assumed scaling explicitly instead of burying it.
/// </para>
/// </remarks>
public static class B3PublicCatalog
{
    /// <summary>The assumed implied-decimal scale of the average CDI rate file.</summary>
    /// <remarks><c>01390000</c> at 5 decimal places reads as 13.90000% per annum.</remarks>
    public const int CdiRateDecimalPlaces = 5;

    /// <summary>The assumed implied-decimal scale of the DI index file.</summary>
    public const int DiIndexDecimalPlaces = 8;

    /// <summary>The default path template for the average CDI rate file.</summary>
    public const string CdiAverageRatePath = "MediaCDI/{yyyyMMdd}.txt";

    /// <summary>The default path template for the DI index file.</summary>
    public const string DiIndexPath = "IndiceDI/{yyyyMMdd}.txt";

    /// <summary>Adds every shipped dataset to a catalog builder.</summary>
    /// <param name="builder">The builder to populate.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static B3FileCatalogBuilder AddPublicDatasets(this B3FileCatalogBuilder builder)
    {
        if (builder is null)
        {
            throw new System.ArgumentNullException(nameof(builder));
        }

        builder.Replace(
            B3PublicDatasets.CdiAverageRate,
            CdiAverageRatePath,
            B3Parsers.SingleValue((text, context) => new CdiAverageRate(
                context.Date,
                B3NumberFormat.ParseImpliedDecimal(text, CdiRateDecimalPlaces))),
            "Average CDI (interbank deposit) rate for the business day, as an annualised percentage.");

        builder.Replace(
            B3PublicDatasets.DiIndex,
            DiIndexPath,
            B3Parsers.SingleValue((text, context) => new DiIndex(
                context.Date,
                B3NumberFormat.ParseImpliedDecimal(text, DiIndexDecimalPlaces))),
            "DI index for the business day.");

        builder.Replace(
            B3PublicDatasets.CdiAverageRateRaw,
            CdiAverageRatePath,
            B3Parsers.SingleImpliedDecimal(CdiRateDecimalPlaces),
            "Average CDI rate as published, retaining the raw digits alongside the scaled value.");

        return builder;
    }

    /// <summary>Builds a catalog containing only the shipped datasets.</summary>
    public static B3FileCatalog CreateDefault() => new B3FileCatalogBuilder().AddPublicDatasets().Build();
}
