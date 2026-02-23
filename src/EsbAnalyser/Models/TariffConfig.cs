namespace EsbAnalyser.Models;

record TariffConfig(
    decimal UnitRateEurPerKwh,
    decimal StandingChargeEurPerDay,
    decimal PsoLevyEurPerDay,
    decimal VatRate,
    decimal ExportRateEurPerKwh);
