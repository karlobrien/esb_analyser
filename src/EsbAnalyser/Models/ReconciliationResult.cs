namespace EsbAnalyser.Models;

record ReconciliationResult(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal  BilledKwh,
    decimal  BilledAmountEur,
    decimal  CalculatedKwh,
    decimal  CalculatedAmountEur,
    decimal  KwhDiffPct,      // (calc - billed) / billed * 100
    decimal  AmountDiffPct);  // (calc - billed) / billed * 100
