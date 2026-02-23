namespace EsbAnalyser.Models;

record UsageSummary(
    DateOnly StartDate,
    DateOnly EndDate,
    int TotalDays,
    decimal TotalImportKwh,
    decimal TotalExportKwh,
    decimal AvgImportKwhPerDay,
    decimal MinImportKwh,
    decimal MaxImportKwh,
    decimal StdDevImportKwh,
    DateOnly? ExportStartDate,
    decimal AvgExportKwhPerDay,
    IReadOnlyList<(DayOfWeek Day, decimal AvgKwh)> WeeklyPattern,
    IReadOnlyList<(int Month, decimal AvgKwh)> MonthlyAverages,
    decimal? TotalCost,
    decimal? TotalExportCredit,
    decimal? NetCost,
    int AnomalyCount);
