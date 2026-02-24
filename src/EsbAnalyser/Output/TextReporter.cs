using System.Globalization;
using EsbAnalyser.Models;

namespace EsbAnalyser.Output;

static class TextReporter
{
    public static void Write(
        UsageSummary s,
        IReadOnlyList<DailyUsage> usages,
        IReadOnlyList<AnomalyDay> anomalies,
        double anomalyThreshold,
        ReconciliationResult? reconciliation = null,
        BillData? bill = null)
    {
        if (s.TotalDays == 0)
        {
            Console.Error.WriteLine("No valid usage records found in input file.");
            return;
        }

        Console.WriteLine("=== ESB Electricity Usage Summary ===");
        Console.WriteLine($"Period : {FormatDate(s.StartDate)} \u2192 {FormatDate(s.EndDate)} ({s.TotalDays} days)");
        Console.WriteLine($"Import : {s.TotalImportKwh:N0} kWh  (avg {s.AvgImportKwhPerDay:F2} kWh/day, min {s.MinImportKwh:F1}, max {s.MaxImportKwh:F1}, stddev {s.StdDevImportKwh:F1})");

        if (s.TotalExportKwh > 0 && s.ExportStartDate.HasValue)
        {
            var since = s.ExportStartDate.Value.ToString("MMM yyyy", CultureInfo.InvariantCulture);
            Console.WriteLine($"Export : {s.TotalExportKwh:N0} kWh  (avg {s.AvgExportKwhPerDay:F2} kWh/day since {since})");
        }
        else
        {
            Console.WriteLine($"Export : {s.TotalExportKwh:N0} kWh");
        }

        if (s.TotalCost.HasValue)
        {
            Console.WriteLine();
            Console.WriteLine("=== Cost ===");
            Console.WriteLine($"Total cost    : \u20ac{s.TotalCost.Value:N2}");
            Console.WriteLine($"Export credit : \u20ac{s.TotalExportCredit!.Value:N2}");
            Console.WriteLine($"Net cost      : \u20ac{s.NetCost!.Value:N2}");
        }
        else
        {
            Console.WriteLine();
            Console.WriteLine("(No tariff config provided — cost calculation skipped. Use --tariff or --bill to add cost analysis.)");
        }

        if (reconciliation is not null)
        {
            var r = reconciliation;
            Console.WriteLine();
            Console.WriteLine($"=== Bill Reconciliation ({FormatDate(r.PeriodStart)} \u2192 {FormatDate(r.PeriodEnd)}) ===");
            Console.WriteLine($"Billed kWh        : {r.BilledKwh:N0} kWh");
            Console.WriteLine($"Calculated kWh    : {r.CalculatedKwh:N0} kWh  ({FormatDiff(r.KwhDiffPct)})");
            Console.WriteLine($"Billed amount     : \u20ac{r.BilledAmountEur:N2}");
            Console.WriteLine($"Calculated amount : \u20ac{r.CalculatedAmountEur:N2}  ({FormatDiff(r.AmountDiffPct)})");
        }

        if (bill is not null && (bill.NightKwh > 0 || bill.DayKwh > 0 || bill.PeakKwh > 0))
        {
            Console.WriteLine();
            Console.WriteLine($"=== TOU Breakdown ({FormatDate(bill.PeriodStart)} \u2192 {FormatDate(bill.PeriodEnd)}) ===");

            var nightCost = bill.NightKwh * bill.NightRateEurPerKwh * (1 + bill.VatRate);
            var dayCost   = bill.DayKwh   * bill.DayRateEurPerKwh   * (1 + bill.VatRate);
            var peakCost  = bill.PeakKwh  * bill.PeakRateEurPerKwh  * (1 + bill.VatRate);

            Console.WriteLine($"Night : {bill.NightKwh,7:F1} kWh  @  \u20ac{bill.NightRateEurPerKwh:F4}/kWh  =  \u20ac{nightCost:N2}  (inc. VAT)");
            Console.WriteLine($"Day   : {bill.DayKwh,7:F1} kWh  @  \u20ac{bill.DayRateEurPerKwh:F4}/kWh  =  \u20ac{dayCost:N2}  (inc. VAT)");
            Console.WriteLine($"Peak  : {bill.PeakKwh,7:F1} kWh  @  \u20ac{bill.PeakRateEurPerKwh:F4}/kWh  =  \u20ac{peakCost:N2}  (inc. VAT)");

            if (bill.NightKwh > 0 && bill.DayRateEurPerKwh > bill.NightRateEurPerKwh)
            {
                var saving = bill.NightKwh * (bill.DayRateEurPerKwh - bill.NightRateEurPerKwh) * (1 + bill.VatRate);
                var diff   = bill.DayRateEurPerKwh - bill.NightRateEurPerKwh;
                Console.WriteLine($"Night saving vs day rate : \u20ac{saving:N2}  ({bill.NightKwh:F1} kWh \u00d7 \u20ac{diff:F4} rate diff, inc. VAT)");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"=== Anomalies (Z > {anomalyThreshold:G}) ===");

        if (anomalies.Count == 0)
        {
            Console.WriteLine("(none)");
        }
        else
        {
            foreach (var a in anomalies.OrderBy(a => a.Usage.Date))
            {
                Console.WriteLine(
                    $"{FormatDate(a.Usage.Date)}  {a.Usage.ImportKwh:F1} kWh  Z={a.ZScore:F1}  (rolling avg {a.RollingMean:F1} kWh)");
            }
        }

        Console.WriteLine();
        Console.WriteLine("=== Weekly Pattern ===");
        WriteRow(s.WeeklyPattern.Select(w =>
            ($"{w.Day.ToString()[..3]}  {w.AvgKwh:F1}", w.AvgKwh)));
        Console.WriteLine("  kWh/day");

        Console.WriteLine();
        Console.WriteLine("=== Monthly Averages ===");
        WriteRow(s.MonthlyAverages.Select(m =>
            ($"{new DateTime(2000, m.Month, 1).ToString("MMM", CultureInfo.InvariantCulture)}  {m.AvgKwh:F1}", m.AvgKwh)));
        Console.WriteLine("  kWh/day");
    }

    static void WriteRow(IEnumerable<(string Label, decimal _)> items)
    {
        Console.Write(string.Join("  ", items.Select(i => i.Label)));
    }

    static string FormatDate(DateOnly d) =>
        d.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);

    static string FormatDiff(decimal pct) =>
        pct >= 0 ? $"+{pct:F1}%" : $"{pct:F1}%";
}
