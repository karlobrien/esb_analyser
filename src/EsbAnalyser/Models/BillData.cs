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
    decimal  TotalAmountEur,
    decimal  DayKwh,
    decimal  NightKwh,
    decimal  PeakKwh,
    decimal  DayRateEurPerKwh,
    decimal  NightRateEurPerKwh,
    decimal  PeakRateEurPerKwh);
