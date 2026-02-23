# Plan: ESB Analyser — Electricity Usage & Cost Analysis Tool

## Context

The user wants a .NET CLI tool to analyse their electricity usage from ESB Networks smart meter data (Ireland). ESB provides a CSV download of daily cumulative meter readings. The user is on Energia Ireland and wants to understand usage patterns, calculate costs, and detect anomalies. The tool should follow the same architecture and conventions as the sibling GcAnalyser project at `/home/obrienk/projects/etl/`.

---

## CSV Data Format

File: `HDF_Daily_kWh_<MPRN>_<date>.csv`

Columns: `MPRN, Meter Serial Number, Read Value, Read Type, Read Date and End Time`

Key observations:
- **Cumulative odometer-style readings** — daily consumption = `today's reading - yesterday's reading`
- Two `Read Type` values:
  - `24 Hr Active Import Register (kWh)` — energy consumed from grid
  - `24 Hr Active Export Register (kWh)` — energy exported to grid (solar, starts June 2025)
- Date format: `dd-MM-yyyy HH:mm`, sorted **newest-first**
- ~2 years of data (~495 import + ~260 export rows = ~990 rows total)

---

## Project Structure

Follow GcAnalyser conventions exactly (same build tooling, same pipeline pattern):

```
esb_analyser/
├── EsbAnalyser.slnx
├── global.json                        (SDK 10.0.100, latestFeature rollForward)
├── Directory.Build.props              (net8.0, LangVersion latest, Nullable enable, TreatWarningsAsErrors true)
├── Directory.Packages.props           (System.CommandLine 2.0.0-beta4.22272.1)
├── CLAUDE.md
├── data/                              (sample CSV files, git-ignored)
└── src/
    └── EsbAnalyser/
        ├── EsbAnalyser.csproj         (OutputType Exe, RootNamespace EsbAnalyser)
        ├── Program.cs                 (System.CommandLine entry point)
        ├── CsvParser.cs               (parse CSV → List<MeterReading>)
        ├── UsageBuilder.cs            (compute daily deltas → List<DailyUsage>)
        ├── Models/
        │   ├── MeterReading.cs        (raw parsed row)
        │   ├── DailyUsage.cs          (derived: date, importKwh, exportKwh, netKwh)
        │   ├── UsageSummary.cs        (aggregated stats)
        │   └── TariffConfig.cs        (rates loaded from JSON config)
        ├── Analysis/
        │   ├── CostCalculator.cs      (daily cost = kWh × unit rate + standing charge + PSO + VAT)
        │   └── AnomalyDetector.cs     (Z-score on 30-day rolling window)
        └── Output/
            ├── TextReporter.cs
            ├── JsonReporter.cs
            └── HtmlReporter.cs
```

---

## CLI Interface

```
EsbAnalyser --input <path.csv> [--tariff <config.json>] [--output text|json|html] [--anomaly-threshold <stddev>]
```

| Option | Default | Description |
|--------|---------|-------------|
| `--input` | required | Path to ESB CSV file |
| `--tariff` | optional | Path to JSON tariff config (see below) |
| `--output` | `text` | Output format: `text`, `json`, or `html` |
| `--anomaly-threshold` | `2.0` | Standard deviations above rolling mean to flag as anomaly |

---

## Tariff Config (JSON file)

To be populated from the Energia bill. Structure:

```json
{
  "unitRateEurPerKwh": 0.0,
  "standingChargeEurPerDay": 0.0,
  "psoLevyEurPerDay": 0.0,
  "vatRate": 0.09,
  "exportRateEurPerKwh": 0.0
}
```

If `--tariff` is not provided, cost calculation is skipped and a notice is shown.

---

## Pipeline (Parse → Analyse → Output)

### 1. CsvParser.cs
- Read CSV, skip header
- Parse each row into `MeterReading(DateOnly Date, decimal ReadValue, ReadType Type)`
- `ReadType` enum: `Import`, `Export`
- Skip unrecognised `Read Type` values gracefully

### 2. UsageBuilder.cs
- Separate readings into Import and Export lists
- Sort each ascending by date
- Compute daily delta between consecutive days (skip first row in each series — no prior day)
- Join Import and Export by date → `DailyUsage(DateOnly Date, decimal ImportKwh, decimal ExportKwh)`
- `NetKwh = ImportKwh - ExportKwh`

### 3. CostCalculator.cs (if tariff provided)
- For each `DailyUsage`: `cost = (ImportKwh × unitRate) + standingCharge + psoLevy`
- Apply VAT: `totalCost = cost × (1 + vatRate)`
- Export credit: `exportCredit = ExportKwh × exportRate`
- Net cost: `netCost = totalCost - exportCredit`

### 4. AnomalyDetector.cs
- For each day, compute 30-day rolling mean and stddev of `ImportKwh`
- Flag day as anomaly if `|ImportKwh - mean| > threshold × stddev`
- Return list of `AnomalyDay(DailyUsage Usage, double ZScore, double RollingMean)`

### 5. UsageSummary
Aggregated stats over the full dataset:
- Total import/export kWh, date range
- Daily average, min, max, stddev
- Weekly and monthly breakdowns (averages per day-of-week, averages per calendar month)
- Total cost (if tariff provided)
- Anomaly count

---

## Output Formats

### Text
```
=== ESB Electricity Usage Summary ===
Period : 22-Feb-2024 → 21-Feb-2026 (730 days)
Import : 6,621 kWh  (avg 9.07 kWh/day, min 3.1, max 18.4)
Export :   326 kWh  (avg 1.26 kWh/day since Jun 2025)

=== Cost (if tariff loaded) ===
Total cost    : €2,310.45
Export credit :   €48.90
Net cost      : €2,261.55

=== Anomalies (Z > 2.0) ===
12-Jan-2025  18.4 kWh  Z=2.8  (rolling avg 10.2 kWh)
...

=== Weekly Pattern ===
Mon  9.8 kWh/day  Tue  9.2  ...

=== Monthly Averages ===
Jan  11.2 kWh/day  Feb  10.8  ...
```

### JSON
JSON Lines: one `summary` object, one `daily` object per day, one `anomaly` object per flagged day.

### HTML
Self-contained HTML with Chart.js (CDN). Charts:
1. **Daily usage over time** — line chart with import/export/net, anomaly markers
2. **Monthly bar chart** — avg kWh per month
3. **Day-of-week heatmap** — avg kWh by day of week
4. **Cost over time** (if tariff provided)

---

## Models (records, following GcAnalyser pattern)

```csharp
record MeterReading(DateOnly Date, decimal ReadValue, ReadType Type);
record DailyUsage(DateOnly Date, decimal ImportKwh, decimal ExportKwh);  // NetKwh = computed property
record DailyUsageWithCost(DailyUsage Usage, decimal? TotalCost, decimal? ExportCredit);
record AnomalyDay(DailyUsage Usage, double ZScore, double RollingMean);
record UsageSummary(...);
record TariffConfig(decimal UnitRateEurPerKwh, decimal StandingChargeEurPerDay, decimal PsoLevyEurPerDay, decimal VatRate, decimal ExportRateEurPerKwh);
```

---

## Verification

```bash
# Build
dotnet build

# Run with sample data (text output)
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_10018467381_22-02-2026.csv

# With tariff config
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_10018467381_22-02-2026.csv --tariff data/tariff.json

# HTML report
dotnet run --project src/EsbAnalyser -- --input data/... --output html > report.html

# JSON output
dotnet run --project src/EsbAnalyser -- --input data/... --output json | jq .
```

---

## Notes

- Add `data/` to `.gitignore` to avoid committing personal meter data
- No test project for now (consistent with GcAnalyser)
- Tariff rates to be filled in once user retrieves Energia bill
