# ESB Analyser

A .NET CLI tool for analysing electricity usage from [ESB Networks](https://www.esbnetworks.ie/) smart meter data (Ireland).

Reads the cumulative daily kWh CSV from the ESB Networks online portal and produces usage summaries, cost estimates, anomaly detection, and bill reconciliation against Energia PDF bills.

## Features

- **Usage summary** — total import/export, daily averages, min/max, std dev over the full data range
- **Cost calculation** — daily cost from tariff rates (unit rate, standing charge, PSO levy, VAT, export credit)
- **Anomaly detection** — Z-score against a 30-day trailing rolling window; flags unusually high or low days
- **Weekly and monthly patterns** — average kWh/day by day-of-week and by month
- **Bill reconciliation** — parse an Energia PDF bill to compare what was billed vs what the tool calculates for the same period
- **Three output formats** — plain text, JSON Lines, or self-contained HTML with Chart.js charts

## Requirements

- .NET 10 SDK

## Getting Started

### 1. Export your meter data

Log in to [ESB Networks](https://myaccount.esbnetworks.ie/), navigate to your meter, and download the daily kWh CSV. It will be named something like `HDF_Daily_kWh_<MPRN>_<date>.csv`. Place it in `data/`.

### 2. Build

```bash
dotnet build
```

### 3. Run

```bash
# Usage summary only
dotnet run --project src/EsbAnalyser -- --input data/HDF_Daily_kWh_...csv

# With an Energia bill PDF (auto-derives tariff rates + shows reconciliation)
dotnet run --project src/EsbAnalyser -- \
  --input data/HDF_Daily_kWh_...csv \
  --bill bills/Energia_Dec2025.pdf

# HTML report
dotnet run --project src/EsbAnalyser -- \
  --input data/HDF_Daily_kWh_...csv \
  --bill bills/Energia_Dec2025.pdf \
  --output html > report.html
```

## CLI Options

| Option | Default | Description |
|--------|---------|-------------|
| `--input` | required | Path to ESB Networks daily kWh CSV |
| `--bill` | optional | Path to Energia bill PDF — auto-derives tariff rates and enables reconciliation |
| `--tariff` | optional | Path to JSON tariff config (overrides bill-derived rates if both provided) |
| `--output` | `text` | Output format: `text`, `json`, or `html` |
| `--anomaly-threshold` | `2.0` | Standard deviations above rolling mean to flag as anomaly |

## Bill PDF Parsing

Place Energia PDF bills in `bills/` (git-ignored) and pass with `--bill`. The parser extracts:

- Billing period
- TOU band units (Day / Night / Peak) → total kWh and effective unit rate
- Standing charge (€/day)
- PSO levy (€/day)
- VAT rate
- Export rate (€/kWh)
- Total amount due

The **effective unit rate** is derived from `(subtotal before VAT − standing − PSO) / total kWh`, which automatically absorbs any Energia loyalty or promotional discounts.

The reconciliation output shows billed vs calculated kWh and amount with a percentage difference.

## Manual Tariff Config

If you prefer to enter rates manually, create `data/tariff.json`:

```json
{
  "unitRateEurPerKwh": 0.0,
  "standingChargeEurPerDay": 0.0,
  "psoLevyEurPerDay": 0.0,
  "vatRate": 0.09,
  "exportRateEurPerKwh": 0.0
}
```

Fill in values from your bill and pass with `--tariff data/tariff.json`.

## Text Output Example

```
=== ESB Electricity Usage Summary ===
Period : 23-Feb-2024 → 21-Feb-2026 (730 days)
Import : 6,671 kWh  (avg 9.14 kWh/day, min 0.1, max 28.9, stddev 4.4)
Export : 2,004 kWh  (avg 7.80 kWh/day since Jun 2025)

=== Cost ===
Total cost    : €2,011.25
Export credit : €370.65
Net cost      : €1,640.60

=== Bill Reconciliation (24-Oct-2025 → 29-Dec-2025) ===
Billed kWh        : 632 kWh
Calculated kWh    : 642 kWh  (+1.6%)
Billed amount     : €172.38
Calculated amount : €174.77  (+1.4%)

=== Anomalies (Z > 2) ===
...

=== Weekly Pattern ===
Mon  9.9  Tue  9.2  Wed  8.6  Thu  9.0  Fri  9.0  Sat  8.5  Sun  9.8  kWh/day

=== Monthly Averages ===
Jan  12.8  Feb  10.7  Mar  11.4  Apr  10.3  May  10.4  Jun  6.9  ...  kWh/day
```

## JSON Output

JSON Lines format — one object per line. Pipe to `jq` for filtering:

```bash
dotnet run --project src/EsbAnalyser -- --input data/... --bill bills/... --output json | jq .
```

Object types in order: `reconciliation` (if bill provided), `summary`, `daily` (one per day), `anomaly`.

## Privacy

`data/` and `bills/` are git-ignored. Never commit your meter CSV or bill PDFs.
