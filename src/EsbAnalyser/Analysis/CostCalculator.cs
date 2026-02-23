using EsbAnalyser.Models;

namespace EsbAnalyser.Analysis;

static class CostCalculator
{
    public static IReadOnlyList<DailyUsageWithCost> Calculate(
        IReadOnlyList<DailyUsage> usages,
        TariffConfig tariff)
    {
        return usages
            .Select(u =>
            {
                var cost         = (u.ImportKwh * tariff.UnitRateEurPerKwh)
                                 + tariff.StandingChargeEurPerDay
                                 + tariff.PsoLevyEurPerDay;
                var totalCost    = cost * (1 + tariff.VatRate);
                var exportCredit = u.ExportKwh * tariff.ExportRateEurPerKwh;
                return new DailyUsageWithCost(u, totalCost, exportCredit);
            })
            .ToList();
    }
}
