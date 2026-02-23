using EsbAnalyser.Models;

namespace EsbAnalyser;

static class UsageSummaryBuilder
{
    public static UsageSummary Build(
        IReadOnlyList<DailyUsage> usages,
        IReadOnlyList<DailyUsageWithCost>? costs,
        IReadOnlyList<AnomalyDay> anomalies)
    {
        if (usages.Count == 0)
            return new UsageSummary(
                DateOnly.MinValue, DateOnly.MinValue, 0,
                0, 0, 0, 0, 0, 0,
                null, 0, [], [], null, null, null, 0);

        var sorted     = usages.OrderBy(u => u.Date).ToList();
        var startDate  = sorted[0].Date;
        var endDate    = sorted[^1].Date;
        var totalDays  = sorted.Count;

        var totalImport = usages.Sum(u => u.ImportKwh);
        var totalExport = usages.Sum(u => u.ExportKwh);
        var avgImport   = totalImport / totalDays;
        var minImport   = usages.Min(u => u.ImportKwh);
        var maxImport   = usages.Max(u => u.ImportKwh);

        var avgDouble = (double)avgImport;
        var stdDev    = (decimal)Math.Sqrt(usages.Average(u => Math.Pow((double)u.ImportKwh - avgDouble, 2)));

        var exportStartDate = sorted.FirstOrDefault(u => u.ExportKwh > 0)?.Date;
        var exportDays      = exportStartDate.HasValue ? sorted.Count(u => u.Date >= exportStartDate.Value) : 0;
        var avgExport       = exportDays > 0 ? totalExport / exportDays : 0m;

        // Weekly pattern, Monday-first (European convention)
        var weekOrder = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                                DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
        var weeklyPattern = weekOrder
            .Select(day =>
            {
                var dayUsages = usages.Where(u => u.Date.DayOfWeek == day).ToList();
                var avg = dayUsages.Count > 0 ? dayUsages.Average(u => u.ImportKwh) : 0m;
                return (day, avg);
            })
            .ToList();

        // Monthly averages by calendar month, only months with data
        var monthlyAverages = usages
            .GroupBy(u => u.Date.Month)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, g.Average(u => u.ImportKwh)))
            .ToList();

        decimal? totalCost         = null;
        decimal? totalExportCredit = null;
        decimal? netCost           = null;

        if (costs is not null)
        {
            totalCost         = costs.Sum(c => c.TotalCost ?? 0m);
            totalExportCredit = costs.Sum(c => c.ExportCredit ?? 0m);
            netCost           = totalCost - totalExportCredit;
        }

        return new UsageSummary(
            startDate, endDate, totalDays,
            totalImport, totalExport, avgImport,
            minImport, maxImport, stdDev,
            exportStartDate, avgExport,
            weeklyPattern, monthlyAverages,
            totalCost, totalExportCredit, netCost,
            anomalies.Count);
    }
}
