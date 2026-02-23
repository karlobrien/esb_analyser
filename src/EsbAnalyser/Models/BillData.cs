namespace EsbAnalyser.Models;

record BillData(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal  UnitRateEurPerKwh,
    decimal  StandingChargeEurPerDay,
    decimal  PsoLevyEurPerDay,
    decimal  VatRate,
    decimal  ExportRateEurPerKwh,
    decimal  TotalKwh,
    decimal  TotalAmountEur);
