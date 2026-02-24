using System.CommandLine;
using System.Text.Json;
using EsbAnalyser;
using EsbAnalyser.Analysis;
using EsbAnalyser.Bills;
using EsbAnalyser.Models;
using EsbAnalyser.Output;

var inputOption     = new Option<FileInfo>("--input", "Path to ESB Networks CSV file") { IsRequired = true };
var tariffOption    = new Option<FileInfo?>("--tariff", "Path to JSON tariff config file");
var billOption      = new Option<FileInfo?>("--bill", "Path to Energia bill PDF (auto-supplies tariff rates and enables reconciliation)");
var outputOption    = new Option<string>("--output", () => "text", "Output format: text, json, or html");
var thresholdOption = new Option<double>("--anomaly-threshold", () => 2.0, "Standard deviations above rolling mean to flag as anomaly");

var root = new RootCommand("ESB Analyser — electricity usage and cost analysis from ESB Networks smart meter data");
root.AddOption(inputOption);
root.AddOption(tariffOption);
root.AddOption(billOption);
root.AddOption(outputOption);
root.AddOption(thresholdOption);

root.SetHandler((input, tariffFile, billFile, output, anomalyThreshold) =>
{
    if (!input.Exists)
    {
        Console.Error.WriteLine($"Error: file not found: {input.FullName}");
        Environment.Exit(1);
    }

    // ── Load bill (optional) ──────────────────────────────────────────────────
    EsbAnalyser.Models.BillData? bill = null;
    if (billFile is not null)
    {
        if (!billFile.Exists)
        {
            Console.Error.WriteLine($"Error: bill file not found: {billFile.FullName}");
            Environment.Exit(1);
        }

        var (parsed, err) = BillParser.Parse(billFile.FullName);
        if (err is not null)
        {
            Console.Error.WriteLine($"Error: {err}");
            Environment.Exit(1);
        }
        bill = parsed;
    }

    // ── Load tariff (explicit file takes precedence over bill-derived rates) ──
    TariffConfig? tariff = null;
    if (tariffFile is not null)
    {
        if (!tariffFile.Exists)
        {
            Console.Error.WriteLine($"Error: tariff file not found: {tariffFile.FullName}");
            Environment.Exit(1);
        }

        var json = File.ReadAllText(tariffFile.FullName);
        tariff = JsonSerializer.Deserialize<TariffConfig>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (tariff is null)
        {
            Console.Error.WriteLine("Error: failed to parse tariff config.");
            Environment.Exit(1);
        }
    }
    else if (bill is not null)
    {
        tariff = new TariffConfig(
            UnitRateEurPerKwh:       bill.UnitRateEurPerKwh,
            StandingChargeEurPerDay: bill.StandingChargeEurPerDay,
            PsoLevyEurPerDay:        bill.PsoLevyEurPerDay,
            VatRate:                 bill.VatRate,
            ExportRateEurPerKwh:     bill.ExportRateEurPerKwh);
    }

    var readings   = CsvParser.Parse(input.FullName);
    var usages     = UsageBuilder.Build(readings);
    var dailyCosts = tariff is not null ? CostCalculator.Calculate(usages, tariff) : null;
    var anomalies  = AnomalyDetector.Detect(usages, anomalyThreshold);
    var summary    = UsageSummaryBuilder.Build(usages, dailyCosts, anomalies);

    var reconciliation = (bill is not null && dailyCosts is not null)
        ? BillReconciler.Reconcile(bill, dailyCosts)
        : null;

    switch (output)
    {
        case "html":
            HtmlReporter.Write(summary, usages, dailyCosts, anomalies, anomalyThreshold, input.FullName, reconciliation, bill);
            break;
        case "json":
            JsonReporter.Write(summary, usages, dailyCosts, anomalies, reconciliation, bill);
            break;
        default:
            TextReporter.Write(summary, usages, anomalies, anomalyThreshold, reconciliation, bill);
            break;
    }

}, inputOption, tariffOption, billOption, outputOption, thresholdOption);

return await root.InvokeAsync(args);
