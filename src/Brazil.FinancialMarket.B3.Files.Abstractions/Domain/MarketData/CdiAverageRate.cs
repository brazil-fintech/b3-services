using Brazil.FinancialMarket.B3.Files.Domain;

namespace Brazil.FinancialMarket.B3.Files.Domain.MarketData;

/// <summary>
/// The average CDI (interbank deposit) rate published for one business day.
/// </summary>
/// <param name="Date">The reference business date.</param>
/// <param name="AnnualRatePercent">
/// The rate as an annualised percentage on a 252 business-day basis — <c>13.90</c> means 13.90% per annum.
/// </param>
/// <remarks>
/// This is the benchmark most Brazilian floating-rate instruments accrue against, so it is the single most
/// requested value in the whole distribution.
/// </remarks>
public sealed record CdiAverageRate(TradeDate Date, decimal AnnualRatePercent)
{
    /// <summary>The rate as a fraction rather than a percentage — <c>0.1390</c> for 13.90% per annum.</summary>
    public decimal AnnualRateFraction => AnnualRatePercent / 100m;
}
