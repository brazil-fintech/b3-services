using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Domain.MarketData;

/// <summary>
/// The DI index published for one business day: the cumulative capitalisation factor of the daily DI rate.
/// </summary>
/// <param name="Date">The reference business date.</param>
/// <param name="Value">The index value.</param>
public sealed record DiIndex(TradeDate Date, decimal Value);
