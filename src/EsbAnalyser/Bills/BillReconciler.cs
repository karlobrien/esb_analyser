using EsbAnalyser.Models;

namespace EsbAnalyser.Bills;

static class BillReconciler
{
    public static ReconciliationResult Reconcile(BillData bill, IReadOnlyList<DailyUsageWithCost> costs)
    {
        var inPeriod = costs
            .Where(c => c.Usage.Date >= bill.PeriodStart && c.Usage.Date <= bill.PeriodEnd)
            .ToList();

        var calculatedKwh    = inPeriod.Sum(c => c.Usage.ImportKwh);
        var calculatedAmount = inPeriod.Sum(c => (c.TotalCost ?? 0m) - (c.ExportCredit ?? 0m));

        var kwhDiffPct    = bill.TotalKwh    == 0 ? 0m : (calculatedKwh    - bill.TotalKwh)    / bill.TotalKwh    * 100m;
        var amountDiffPct = bill.TotalAmountEur == 0 ? 0m : (calculatedAmount - bill.TotalAmountEur) / bill.TotalAmountEur * 100m;

        return new ReconciliationResult(
            PeriodStart:          bill.PeriodStart,
            PeriodEnd:            bill.PeriodEnd,
            BilledKwh:            bill.TotalKwh,
            BilledAmountEur:      bill.TotalAmountEur,
            CalculatedKwh:        calculatedKwh,
            CalculatedAmountEur:  calculatedAmount,
            KwhDiffPct:           Math.Round(kwhDiffPct,    2),
            AmountDiffPct:        Math.Round(amountDiffPct, 2));
    }
}
