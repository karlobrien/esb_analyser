# ESB Analyser - Build Instructions

## Overview

A .NET 8 CLI tool for analysing electricity usage from ESB Networks smart meter data (Ireland). The tool reads the cumulative daily kWh CSV exported from ESB's online portal and produces usage summaries, cost estimates, and anomaly detection reports.

## Project Setup

```bash
dotnet build
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_<MPRN>_<date>.csv
```

## CLI Interface

```
EsbAnalyser --input <path.csv> [--tariff <config.json>] [--output text|json|html] [--anomaly-threshold <stddev>]
```

| Option | Default | Description |
|--------|---------|-------------|
| `--input` | required | Path to ESB CSV file |
| `--tariff` | optional | Path to JSON tariff config |
| `--output` | `text` | Output format: `text`, `json`, or `html` |
| `--anomaly-threshold` | `2.0` | Standard deviations to flag as anomaly |

## Tariff Config (data/tariff.json)

```json
{
  "unitRateEurPerKwh": 0.0,
  "standingChargeEurPerDay": 0.0,
  "psoLevyEurPerDay": 0.0,
  "vatRate": 0.09,
  "exportRateEurPerKwh": 0.0
}
```

Fill in values from your Energia bill. If `--tariff` is not provided, cost calculation is skipped.

## Project Structure

```
src/EsbAnalyser/
  Program.cs               -- entry point, CLI arg parsing
  CsvParser.cs             -- parse ESB CSV → List<MeterReading>
  UsageBuilder.cs          -- compute daily deltas → List<DailyUsage>
  UsageSummaryBuilder.cs   -- aggregate stats → UsageSummary
  Models/
    MeterReading.cs        -- raw parsed row (Date, ReadValue, ReadType)
    DailyUsage.cs          -- derived: date, importKwh, exportKwh, netKwh
    DailyUsageWithCost.cs  -- daily usage + calculated cost
    AnomalyDay.cs          -- flagged anomaly: usage + Z-score + rolling mean
    UsageSummary.cs        -- aggregated stats record
    TariffConfig.cs        -- tariff rates from JSON config
  Analysis/
    CostCalculator.cs      -- (importKwh × unitRate + standing + pso) × (1+vat)
    AnomalyDetector.cs     -- Z-score on 30-day trailing rolling window
  Output/
    TextReporter.cs        -- human-readable console output
    JsonReporter.cs        -- JSON Lines: summary + daily + anomaly objects
    HtmlReporter.cs        -- self-contained HTML with Chart.js charts
```

## CSV Format

File: `HDF_Daily_kWh_<MPRN>_<date>.csv`
Columns: `MPRN, Meter Serial Number, Read Value, Read Type, Read Date and End Time`

- Readings are **cumulative** (odometer-style) — consumption = today − yesterday
- Two read types: Import (from grid) and Export (solar panels, from Jun 2025)
- Date format: `dd-MM-yyyy HH:mm`, sorted newest-first in file
- ~2 years of data (~990 rows total)

## Verification

```bash
# Text output
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_10018467381_22-02-2026.csv

# With tariff config
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_10018467381_22-02-2026.csv --tariff data/tariff.json

# HTML report
dotnet run --project src/EsbAnalyser -- --input data/... --output html > report.html

# JSON output
dotnet run --project src/EsbAnalyser -- --input data/... --output json | jq .
```

## Notes

- `data/` is git-ignored — never commit personal meter data
- No test project (consistent with GcAnalyser sibling project)
- Follow GcAnalyser conventions: static builders, positional records, IReadOnlyList<T>
