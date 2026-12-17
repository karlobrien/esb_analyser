using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EsbAnalyser.Models;
using UglyToad.PdfPig;  // namespace stays UglyToad.PdfPig regardless of NuGet package name

namespace EsbAnalyser.Bills;

static partial class BillParser
{
    public static (BillData? Bill, string? Error) Parse(string path)
    {
        string text;
        try
        {
            var sb = new StringBuilder();
            using var doc = PdfDocument.Open(path);
            foreach (var page in doc.GetPages())
                sb.AppendLine(page.Text);
            text = sb.ToString();
        }
        catch (Exception ex)
        {
            return (null, $"Failed to open PDF '{path}': {ex.Message}");
        }

        // ── Billing period ────────────────────────────────────────────────────
        // e.g. "BillingPeriod24/10/2025-29/12/2025" (text runs together in Energia PDFs)
        var periodMatch = PeriodRegex().Match(text);
        if (!periodMatch.Success)
        {
            DumpRawText(text);
            return (null, "Could not find billing period in bill. Check stderr for raw text.");
        }
        var periodStart = DateOnly.ParseExact(periodMatch.Groups[1].Value, "dd/MM/yyyy", CultureInfo.InvariantCulture);
        var periodEnd   = DateOnly.ParseExact(periodMatch.Groups[2].Value, "dd/MM/yyyy", CultureInfo.InvariantCulture);
        var billDays    = periodEnd.DayNumber - periodStart.DayNumber;  // e.g. 66

        // ── Standing charge ───────────────────────────────────────────────────
        // e.g. "StandingCharge66daysat€0.66perday€43.56"
        var standingMatch = StandingChargeRegex().Match(text);
        if (!standingMatch.Success)
        {
            DumpRawText(text);
            return (null, "Could not find standing charge in bill. Check stderr for raw text.");
        }
        var standingEurPerDay = decimal.Parse(standingMatch.Groups[1].Value, CultureInfo.InvariantCulture);
        var standingTotal     = decimal.Parse(standingMatch.Groups[2].Value, CultureInfo.InvariantCulture);

        // ── TOU unit bands (Day / Night / Peak) ───────────────────────────────
        // e.g. "Day169.724Unitsat€0.3865perUnit€65.60"
        //      "Night407.254Unitsat€0.2125perUnit€86.54"
        //      "Peak54.889Unitsat€0.434perUnit€23.82"
        var touMatches = TouBandRegex().Matches(text);
        if (touMatches.Count == 0)
        {
            DumpRawText(text);
            return (null, "Could not find any unit rate entries in bill. Check stderr for raw text.");
        }
        var dayKwh   = 0m; var nightKwh   = 0m; var peakKwh   = 0m;
        var dayRate  = 0m; var nightRate  = 0m; var peakRate  = 0m;
        foreach (Match m in touMatches)
        {
            var band = m.Groups[1].Value;
            var kwh  = decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            var rate = decimal.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            switch (band)
            {
                case "Day":   dayKwh   = kwh; dayRate   = rate; break;
                case "Night": nightKwh = kwh; nightRate = rate; break;
                case "Peak":  peakKwh  = kwh; peakRate  = rate; break;
            }
        }
        var totalKwh = dayKwh + nightKwh + peakKwh;

        // ── PSO levy ──────────────────────────────────────────────────────────
        // e.g. "PublicServiceObligationLevy-2monthsat€2.01€4.02"
        // Second € is the period total; derive per-day from billing days.
        var psoMatch     = PsoLevyRegex().Match(text);
        var psoTotal     = psoMatch.Success
                           ? decimal.Parse(psoMatch.Groups[1].Value, CultureInfo.InvariantCulture)
                           : 0m;
        var psoEurPerDay = billDays > 0 ? psoTotal / billDays : 0m;

        // ── Subtotal before VAT ───────────────────────────────────────────────
        // e.g. "SubTotalbeforeVAT€172.51"
        var subtotalMatch = SubtotalRegex().Match(text);
        if (!subtotalMatch.Success)
        {
            DumpRawText(text);
            return (null, "Could not find subtotal before VAT in bill. Check stderr for raw text.");
        }
        var subtotalBeforeVat = decimal.Parse(subtotalMatch.Groups[1].Value, CultureInfo.InvariantCulture);

        // ── Effective unit rate (absorbs any loyalty/promotional discount) ────
        // energy cost ex-VAT = subtotal − standing − PSO
        var energyCostExVat   = subtotalBeforeVat - standingTotal - psoTotal;
        var unitRateEurPerKwh = totalKwh > 0 ? energyCostExVat / totalKwh : 0m;

        // ── VAT rate ──────────────────────────────────────────────────────────
        // e.g. "VATon€172.51at9%€15.53"
        var vatMatch = VatRegex().Match(text);
        if (!vatMatch.Success)
        {
            DumpRawText(text);
            return (null, "Could not find VAT rate in bill. Check stderr for raw text.");
        }
        var vatRate = decimal.Parse(vatMatch.Groups[1].Value, CultureInfo.InvariantCulture) / 100m;

        // ── Export rate (optional) ────────────────────────────────────────────
        // e.g. "ExportUnits84.66at€-0.185perunit€15.66CR"
        var exportMatch         = ExportRateRegex().Match(text);
        var exportRateEurPerKwh = exportMatch.Success
                                  ? decimal.Parse(exportMatch.Groups[1].Value, CultureInfo.InvariantCulture)
                                  : 0m;

        // ── Total transactions for period ─────────────────────────────────────
        // e.g. "Totaltransactionsforthisperiod€172.38"
        // This is what you actually pay: subtotal + VAT − export credit.
        var totalMatch = TotalTransactionsRegex().Match(text);
        if (!totalMatch.Success)
        {
            DumpRawText(text);
            return (null, "Could not find total transactions in bill. Check stderr for raw text.");
        }
        var totalAmountEur = decimal.Parse(totalMatch.Groups[1].Value, CultureInfo.InvariantCulture);

        return (new BillData(
            PeriodStart:             periodStart,
            PeriodEnd:               periodEnd,
            UnitRateEurPerKwh:       Math.Round(unitRateEurPerKwh, 5),
            StandingChargeEurPerDay: standingEurPerDay,
            PsoLevyEurPerDay:        Math.Round(psoEurPerDay, 5),
            VatRate:                 vatRate,
            ExportRateEurPerKwh:     exportRateEurPerKwh,
            TotalKwh:                Math.Round(totalKwh, 3),
            TotalAmountEur:          totalAmountEur,
            DayKwh:                  Math.Round(dayKwh,   3),
            NightKwh:                Math.Round(nightKwh, 3),
            PeakKwh:                 Math.Round(peakKwh,  3),
            DayRateEurPerKwh:        dayRate,
            NightRateEurPerKwh:      nightRate,
            PeakRateEurPerKwh:       peakRate), null);
    }

    static void DumpRawText(string text)
    {
        Console.Error.WriteLine("[BillParser] Raw PDF text for debugging:");
        Console.Error.WriteLine(text);
    }

    // BillingPeriod dd/MM/yyyy-dd/MM/yyyy (text runs together, no spaces)
    [GeneratedRegex(@"BillingPeriod(\d{2}/\d{2}/\d{4})-(\d{2}/\d{2}/\d{4})")]
    private static partial Regex PeriodRegex();

    // StandingCharge N days at €X.XX perday €total
    [GeneratedRegex(@"StandingCharge\d+daysat€([\d.]+)perday€([\d.]+)")]
    private static partial Regex StandingChargeRegex();

    // TOU bands — capture band name, unit count, and rate per unit
    [GeneratedRegex(@"(Day|Night|Peak)([\d.]+)Unitsat€([\d.]+)perUnit€[\d.]+")]
    private static partial Regex TouBandRegex();

    // PSO levy: second € amount is the period total
    [GeneratedRegex(@"PublicServiceObligationLevy[^€]+€[\d.]+€([\d.]+)")]
    private static partial Regex PsoLevyRegex();

    // Subtotal before VAT
    [GeneratedRegex(@"SubTotalbeforeVAT€([\d.]+)")]
    private static partial Regex SubtotalRegex();

    // VAT percentage: "VATon€172.51at9%"
    [GeneratedRegex(@"VATon€[\d.]+at(\d+(?:\.\d+)?)%")]
    private static partial Regex VatRegex();

    // Export rate from "ExportUnits N at €-X.XXX perunit"
    [GeneratedRegex(@"ExportUnits[\d.]+at€-([\d.]+)perunit")]
    private static partial Regex ExportRateRegex();

    // Total transactions for this billing period
    [GeneratedRegex(@"Totaltransactionsforthisperiod€([\d.]+)")]
    private static partial Regex TotalTransactionsRegex();
}
