using System.Text.Json;
using EsbAnalyser.Models;

namespace EsbAnalyser.Output;

static class JsonReporter
{
    public static void Write(
        UsageSummary summary,
        IReadOnlyList<DailyUsage> usages,
        IReadOnlyList<DailyUsageWithCost>? costs,
        IReadOnlyList<AnomalyDay> anomalies,
        ReconciliationResult? reconciliation = null,
        BillData? bill = null)
    {
        if (reconciliation is not null)
        {
            var r = reconciliation;
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                type                 = "reconciliation",
                periodStart          = r.PeriodStart.ToString("yyyy-MM-dd"),
                periodEnd            = r.PeriodEnd.ToString("yyyy-MM-dd"),
                billedKwh            = r.BilledKwh,
                billedAmountEur      = r.BilledAmountEur,
                calculatedKwh        = r.CalculatedKwh,
                calculatedAmountEur  = r.CalculatedAmountEur,
                kwhDiffPct           = r.KwhDiffPct,
                amountDiffPct        = r.AmountDiffPct
            }));
        }

        if (bill is not null && (bill.NightKwh > 0 || bill.DayKwh > 0 || bill.PeakKwh > 0))
        {
            var nightCost   = bill.NightKwh * bill.NightRateEurPerKwh * (1 + bill.VatRate);
            var dayCost     = bill.DayKwh   * bill.DayRateEurPerKwh   * (1 + bill.VatRate);
            var peakCost    = bill.PeakKwh  * bill.PeakRateEurPerKwh  * (1 + bill.VatRate);
            var nightSaving = bill.DayRateEurPerKwh > bill.NightRateEurPerKwh
                              ? bill.NightKwh * (bill.DayRateEurPerKwh - bill.NightRateEurPerKwh) * (1 + bill.VatRate)
                              : 0m;
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                type                    = "tou",
                periodStart             = bill.PeriodStart.ToString("yyyy-MM-dd"),
                periodEnd               = bill.PeriodEnd.ToString("yyyy-MM-dd"),
                nightKwh                = bill.NightKwh,
                nightRateEurPerKwh      = bill.NightRateEurPerKwh,
                nightCostEur            = Math.Round(nightCost,   2),
                dayKwh                  = bill.DayKwh,
                dayRateEurPerKwh        = bill.DayRateEurPerKwh,
                dayCostEur              = Math.Round(dayCost,     2),
                peakKwh                 = bill.PeakKwh,
                peakRateEurPerKwh       = bill.PeakRateEurPerKwh,
                peakCostEur             = Math.Round(peakCost,    2),
                nightSavingVsDayRateEur = Math.Round(nightSaving, 2)
            }));
        }

        Console.WriteLine(JsonSerializer.Serialize(new
        {
            type               = "summary",
            startDate          = summary.StartDate.ToString("yyyy-MM-dd"),
            endDate            = summary.EndDate.ToString("yyyy-MM-dd"),
            totalDays          = summary.TotalDays,
            totalImportKwh     = summary.TotalImportKwh,
            totalExportKwh     = summary.TotalExportKwh,
            avgImportKwhPerDay = summary.AvgImportKwhPerDay,
            minImportKwh       = summary.MinImportKwh,
            maxImportKwh       = summary.MaxImportKwh,
            stdDevImportKwh    = summary.StdDevImportKwh,
            exportStartDate    = summary.ExportStartDate?.ToString("yyyy-MM-dd"),
            avgExportKwhPerDay = summary.AvgExportKwhPerDay,
            totalCost          = summary.TotalCost,
            totalExportCredit  = summary.TotalExportCredit,
            netCost            = summary.NetCost,
            anomalyCount       = summary.AnomalyCount
        }));

        var costByDate   = costs?.ToDictionary(c => c.Usage.Date, c => c)
                           ?? new Dictionary<DateOnly, DailyUsageWithCost>();
        var anomalyDates = new HashSet<DateOnly>(anomalies.Select(a => a.Usage.Date));

        foreach (var u in usages.OrderBy(u => u.Date))
        {
            costByDate.TryGetValue(u.Date, out var cost);
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                type         = "daily",
                date         = u.Date.ToString("yyyy-MM-dd"),
                importKwh    = u.ImportKwh,
                exportKwh    = u.ExportKwh,
                netKwh       = u.NetKwh,
                totalCost    = cost?.TotalCost,
                exportCredit = cost?.ExportCredit,
                isAnomaly    = anomalyDates.Contains(u.Date)
            }));
        }

        foreach (var a in anomalies.OrderBy(a => a.Usage.Date))
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                type        = "anomaly",
                date        = a.Usage.Date.ToString("yyyy-MM-dd"),
                importKwh   = a.Usage.ImportKwh,
                zScore      = a.ZScore,
                rollingMean = a.RollingMean
            }));
        }
    }
}
