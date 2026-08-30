using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Domain.MarketData;

/// <summary>
/// A single value read from a file that holds exactly one number for the day, kept with the raw text it
/// was derived from.
/// </summary>
/// <param name="Date">The reference business date.</param>
/// <param name="Value">The parsed value.</param>
/// <param name="RawText">The file content exactly as published, before scaling.</param>
/// <remarks>
/// Preserving <paramref name="RawText"/> matters for reconciliation: when a scaling convention turns out to
/// be wrong for a feed, the original digits are still on hand without a re-download.
/// </remarks>
public sealed record B3ScalarValue(TradeDate Date, decimal Value, string RawText);
