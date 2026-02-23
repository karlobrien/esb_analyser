# ESB Analyser - Build Instructions

## Overview

A .NET 10 CLI tool for analysing electricity usage from ESB Networks smart meter data (Ireland). The tool reads the cumulative daily kWh CSV exported from ESB's online portal and produces usage summaries, cost estimates, anomaly detection reports, and bill reconciliation.

## Project Setup

```bash
dotnet build
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_<MPRN>_<date>.csv
```

## CLI Interface

```
EsbAnalyser --input <path.csv> [--bill <bill.pdf>] [--tariff <config.json>] [--output text|json|html] [--anomaly-threshold <stddev>]
```

| Option | Default | Description |
|--------|---------|-------------|
| `--input` | required | Path to ESB CSV file |
| `--bill` | optional | Path to Energia bill PDF — auto-derives tariff rates and enables reconciliation |
| `--tariff` | optional | Path to JSON tariff config (overrides bill-derived rates if both provided) |
| `--output` | `text` | Output format: `text`, `json`, or `html` |
| `--anomaly-threshold` | `2.0` | Standard deviations to flag as anomaly |

## Bill PDF Parsing

Place Energia PDF bills in `bills/` (git-ignored). Pass with `--bill`:

```bash
dotnet run --project src/EsbAnalyser -- --input data/... --bill bills/Energia_Dec2025.pdf
```

`BillParser` extracts from the PDF:
- Billing period
- TOU band units (Day / Night / Peak) → total kWh
- Standing charge (€/day)
- PSO levy (total ÷ billing days → €/day)
- VAT rate
- Export rate (€/kWh)
- Subtotal before VAT → effective unit rate = (subtotal − standing − PSO) / totalKwh

The effective unit rate absorbs any loyalty/promotional discounts automatically.

`BillReconciler` then filters calculated daily costs to the billing period and compares billed vs calculated kWh and amount.

On parse failure the raw PDF text is written to stderr for regex debugging.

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

Use `--tariff` for manual rate entry. If neither `--tariff` nor `--bill` is provided, cost calculation is skipped.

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
    BillData.cs            -- parsed bill: period, rates, total kWh, total amount
    ReconciliationResult.cs -- billed vs calculated kWh/amount with diff %
  Analysis/
    CostCalculator.cs      -- (importKwh × unitRate + standing + pso) × (1+vat)
    AnomalyDetector.cs     -- Z-score on 30-day trailing rolling window
  Bills/
    BillParser.cs          -- PdfPig + GeneratedRegex → BillData
    BillReconciler.cs      -- filter costs to billing period → ReconciliationResult
  Output/
    TextReporter.cs        -- human-readable console output
    JsonReporter.cs        -- JSON Lines: reconciliation + summary + daily + anomaly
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

# With bill PDF (auto-derives tariff + shows reconciliation)
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_10018467381_22-02-2026.csv --bill bills/bill.pdf

# With manual tariff config
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_10018467381_22-02-2026.csv --tariff data/tariff.json

# HTML report
dotnet run --project src/EsbAnalyser -- --input data/... --bill bills/... --output html > report.html

# JSON output
dotnet run --project src/EsbAnalyser -- --input data/... --bill bills/... --output json | jq .
```

## Git Workflow

Always work on a branch — never commit directly to `main`. Use the `/git-naming-convention` skill to generate branch names and commit messages:

```
karl/<type>/<snake_case_description>   e.g. karl/feature/add_bill_pdf_parsing
```

## Notes

- `data/` and `bills/` are git-ignored — never commit personal meter data or bills
- No test project (consistent with GcAnalyser sibling project)
- Follow GcAnalyser conventions: static builders, positional records, IReadOnlyList<T>
- PdfPig NuGet package name is `PdfPig`; C# namespace is `UglyToad.PdfPig`
- BillParser regex patterns are calibrated to Energia's TOU tariff PDF layout (text runs together with no spaces)
