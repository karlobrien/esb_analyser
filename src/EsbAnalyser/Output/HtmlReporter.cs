using System.Globalization;
using System.Text.Json;
using EsbAnalyser.Models;

namespace EsbAnalyser.Output;

static class HtmlReporter
{
    public static void Write(
        UsageSummary summary,
        IReadOnlyList<DailyUsage> usages,
        IReadOnlyList<DailyUsageWithCost>? costs,
        IReadOnlyList<AnomalyDay> anomalies,
        double anomalyThreshold,
        string inputPath,
        ReconciliationResult? reconciliation = null,
        BillData? bill = null)
    {
        var costByDate   = costs?.ToDictionary(c => c.Usage.Date, c => c)
                           ?? new Dictionary<DateOnly, DailyUsageWithCost>();
        var anomalyDates = new HashSet<DateOnly>(anomalies.Select(a => a.Usage.Date));

        var dailyData = usages.OrderBy(u => u.Date).Select(u =>
        {
            costByDate.TryGetValue(u.Date, out var cost);
            return new
            {
                d  = u.Date.ToString("yyyy-MM-dd"),
                i  = u.ImportKwh,
                e  = u.ExportKwh,
                n  = u.NetKwh,
                c  = cost?.TotalCost,
                xc = cost?.ExportCredit,
                a  = anomalyDates.Contains(u.Date)
            };
        }).ToList();

        // Per month-year for trend chart
        var monthlyTrend = usages
            .GroupBy(u => new { u.Date.Year, u.Date.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new
            {
                label  = new DateTime(g.Key.Year, g.Key.Month, 1).ToString("MMM yy", CultureInfo.InvariantCulture),
                avgKwh = g.Average(u => u.ImportKwh)
            })
            .ToList();

        var weekNames = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        var weekOrder = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                                DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
        var weeklyData = weekOrder.Zip(weekNames)
            .Select(w =>
            {
                var match = summary.WeeklyPattern.FirstOrDefault(p => p.Day == w.First);
                return new { day = w.Second, avgKwh = match.AvgKwh };
            })
            .ToList();

        object? touData = (bill is not null && (bill.NightKwh > 0 || bill.DayKwh > 0 || bill.PeakKwh > 0)) ? new
        {
            periodStart             = bill.PeriodStart.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            periodEnd               = bill.PeriodEnd.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            nightKwh                = bill.NightKwh,
            nightRate               = bill.NightRateEurPerKwh,
            nightCost               = Math.Round(bill.NightKwh * bill.NightRateEurPerKwh * (1 + bill.VatRate), 2),
            dayKwh                  = bill.DayKwh,
            dayRate                 = bill.DayRateEurPerKwh,
            dayCost                 = Math.Round(bill.DayKwh   * bill.DayRateEurPerKwh   * (1 + bill.VatRate), 2),
            peakKwh                 = bill.PeakKwh,
            peakRate                = bill.PeakRateEurPerKwh,
            peakCost                = Math.Round(bill.PeakKwh  * bill.PeakRateEurPerKwh  * (1 + bill.VatRate), 2),
            nightSavingVsDayRate    = bill.DayRateEurPerKwh > bill.NightRateEurPerKwh
                                      ? Math.Round(bill.NightKwh * (bill.DayRateEurPerKwh - bill.NightRateEurPerKwh) * (1 + bill.VatRate), 2)
                                      : 0m
        } : null;

        object? reconciliationData = reconciliation is not null ? new
        {
            periodStart         = reconciliation.PeriodStart.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            periodEnd           = reconciliation.PeriodEnd.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
            billedKwh           = reconciliation.BilledKwh,
            billedAmountEur     = reconciliation.BilledAmountEur,
            calculatedKwh       = reconciliation.CalculatedKwh,
            calculatedAmountEur = reconciliation.CalculatedAmountEur,
            kwhDiffPct          = reconciliation.KwhDiffPct,
            amountDiffPct       = reconciliation.AmountDiffPct
        } : null;

        var json = JsonSerializer.Serialize(new
        {
            summary = new
            {
                title              = Path.GetFileName(inputPath),
                generated          = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                startDate          = summary.StartDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                endDate            = summary.EndDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
                totalDays          = summary.TotalDays,
                totalImportKwh     = summary.TotalImportKwh,
                totalExportKwh     = summary.TotalExportKwh,
                avgImportKwhPerDay = summary.AvgImportKwhPerDay,
                minImportKwh       = summary.MinImportKwh,
                maxImportKwh       = summary.MaxImportKwh,
                stdDevImportKwh    = summary.StdDevImportKwh,
                exportStartDate    = summary.ExportStartDate?.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                avgExportKwhPerDay = summary.AvgExportKwhPerDay,
                totalCost          = summary.TotalCost,
                totalExportCredit  = summary.TotalExportCredit,
                netCost            = summary.NetCost,
                anomalyCount       = summary.AnomalyCount,
                anomalyThreshold
            },
            tou            = touData,
            reconciliation = reconciliationData,
            daily    = dailyData,
            monthly  = monthlyTrend,
            weekly   = weeklyData,
            anomalies = anomalies.OrderBy(a => a.Usage.Date).Select(a => new
            {
                date        = a.Usage.Date.ToString("yyyy-MM-dd"),
                importKwh   = a.Usage.ImportKwh,
                zScore      = a.ZScore,
                rollingMean = a.RollingMean
            }).ToList()
        });

        Console.Write(Template.Replace("/*DATA*/", json));
    }

    private const string Template = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>ESB Usage Report</title>
<script src="https://cdn.jsdelivr.net/npm/chart.js@4.4.0/dist/chart.umd.min.js"></script>
<style>
*{box-sizing:border-box;margin:0;padding:0}
body{background:#1a1a2e;color:#e0e0e0;font-family:'Segoe UI',system-ui,monospace;padding:1.5em 2em;line-height:1.5}
h1{color:#4ecdc4;font-size:1.6em;margin-bottom:0.2em}
.subtitle{color:#64748b;font-size:0.85em;margin-bottom:1.5em}
h2{color:#96ceb4;font-size:1.1em;border-bottom:1px solid #1e3a5f;padding-bottom:0.3em;margin:1.5em 0 0.8em}
.stats-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:0.8em;margin-bottom:1.5em}
.stat-box{background:#16213e;border:1px solid #1e3a5f;border-radius:8px;padding:0.9em 1em}
.stat-label{color:#94a3b8;font-size:0.75em;text-transform:uppercase;letter-spacing:0.05em;margin-bottom:0.3em}
.stat-value{color:#e2e8f0;font-size:1.25em;font-weight:600}
.stat-unit{color:#64748b;font-size:0.75em;margin-left:0.3em}
.stat-box.highlight .stat-value{color:#4ecdc4}
.stat-box.warn .stat-value{color:#ff6b6b}
.chart-wrap{background:#16213e;border:1px solid #1e3a5f;border-radius:8px;padding:1em;margin-bottom:1em}
.chart-row{display:grid;grid-template-columns:1fr 1fr;gap:1em}
canvas{max-height:280px}
table{width:100%;border-collapse:collapse;font-size:0.85em}
th{background:#0f3460;color:#94a3b8;padding:0.5em 0.7em;text-align:left;font-weight:500}
td{padding:0.4em 0.7em;border-bottom:1px solid #1e293b}
.anomaly-row td{color:#ff9f9f}
.no-data{color:#64748b;font-style:italic;padding:1em 0}
footer{margin-top:2em;color:#475569;font-size:0.75em;border-top:1px solid #1e293b;padding-top:0.8em}
</style>
</head>
<body>
<h1>ESB Electricity Usage Report</h1>
<p class="subtitle" id="subtitle"></p>

<div class="stats-grid" id="statsGrid"></div>

<h2>Daily Usage</h2>
<div class="chart-wrap"><canvas id="dailyChart"></canvas></div>

<div class="chart-row">
<div>
<h2>Monthly Averages</h2>
<div class="chart-wrap"><canvas id="monthlyChart"></canvas></div>
</div>
<div>
<h2>Weekly Pattern</h2>
<div class="chart-wrap"><canvas id="weeklyChart"></canvas></div>
</div>
</div>

<div id="costSection">
<h2>Daily Cost</h2>
<div class="chart-wrap"><canvas id="costChart"></canvas></div>
</div>

<div id="reconciliationSection"></div>

<div id="touSection"></div>

<h2>Anomalies</h2>
<div id="anomaliesSection"></div>

<footer>EsbAnalyser &mdash; ESB Networks smart meter data analysis</footer>

<script>
const d = /*DATA*/;

// Subtitle
document.getElementById('subtitle').textContent =
  d.summary.title + ' — Generated ' + d.summary.generated;

// ── Stats grid ───────────────────────────────────────────────────────────────
const stats = [
  {label:'Period', value:d.summary.startDate + ' → ' + d.summary.endDate,
   unit:d.summary.totalDays + ' days', cls:'highlight'},
  {label:'Total Import', value:Number(d.summary.totalImportKwh).toLocaleString('en-IE',{maximumFractionDigits:0}), unit:'kWh'},
  {label:'Avg Import', value:Number(d.summary.avgImportKwhPerDay).toFixed(2), unit:'kWh/day'},
  {label:'Min / Max', value:Number(d.summary.minImportKwh).toFixed(1)+' / '+Number(d.summary.maxImportKwh).toFixed(1), unit:'kWh'},
  {label:'Std Dev', value:Number(d.summary.stdDevImportKwh).toFixed(2), unit:'kWh'},
];
if (d.summary.totalExportKwh > 0) {
  stats.push({label:'Total Export', value:Number(d.summary.totalExportKwh).toLocaleString('en-IE',{maximumFractionDigits:0}), unit:'kWh'});
  const exportSince = d.summary.exportStartDate ? ' since ' + d.summary.exportStartDate : '';
  stats.push({label:'Avg Export', value:Number(d.summary.avgExportKwhPerDay).toFixed(2), unit:'kWh/day' + exportSince});
}
if (d.summary.totalCost != null) {
  stats.push({label:'Total Cost', value:'€'+Number(d.summary.totalCost).toFixed(2), unit:'incl. VAT'});
  stats.push({label:'Export Credit', value:'€'+Number(d.summary.totalExportCredit).toFixed(2), unit:''});
  stats.push({label:'Net Cost', value:'€'+Number(d.summary.netCost).toFixed(2), unit:'', cls:'highlight'});
}
stats.push({label:'Anomalies', value:d.summary.anomalyCount,
  unit:'Z > '+d.summary.anomalyThreshold, cls:d.summary.anomalyCount > 0 ? 'warn' : ''});

const grid = document.getElementById('statsGrid');
for (const s of stats) {
  const box = document.createElement('div');
  box.className = 'stat-box ' + (s.cls || '');
  box.innerHTML = '<div class="stat-label">'+s.label+'</div>'
    +'<div class="stat-value">'+s.value+'<span class="stat-unit">'+s.unit+'</span></div>';
  grid.appendChild(box);
}

// ── Chart defaults ───────────────────────────────────────────────────────────
Chart.defaults.color = '#94a3b8';
Chart.defaults.borderColor = '#1e3a5f';
const gridColor = '#1e3a5f';

// ── Daily chart ─────────────────────────────────────────────────────────────
const dates      = d.daily.map(function(r){ return r.d; });
const importVals = d.daily.map(function(r){ return r.i; });
const exportVals = d.daily.map(function(r){ return r.e; });
const netVals    = d.daily.map(function(r){ return r.n; });
const anomalyPts = d.daily.filter(function(r){ return r.a; })
                          .map(function(r){ return {x: r.d, y: r.i}; });

new Chart(document.getElementById('dailyChart').getContext('2d'), {
  type: 'line',
  data: {
    labels: dates,
    datasets: [
      {label:'Import kWh', data:importVals, borderColor:'#4ecdc4',
       backgroundColor:'rgba(78,205,196,0.08)', borderWidth:1.5,
       pointRadius:0, tension:0.3, fill:true},
      {label:'Export kWh', data:exportVals, borderColor:'#45b7d1',
       backgroundColor:'rgba(69,183,209,0.06)', borderWidth:1.5,
       pointRadius:0, tension:0.3, fill:true},
      {label:'Net kWh', data:netVals, borderColor:'#96ceb4',
       borderWidth:1, pointRadius:0, tension:0.3},
      {label:'Anomaly', data:anomalyPts, type:'scatter',
       parsing:{xAxisKey:'x', yAxisKey:'y'},
       backgroundColor:'#ff6b6b', pointRadius:5, pointStyle:'triangle'}
    ]
  },
  options:{
    responsive:true, maintainAspectRatio:true,
    plugins:{legend:{labels:{boxWidth:12}}},
    scales:{
      x:{ticks:{maxTicksLimit:12, maxRotation:0}, grid:{color:gridColor}},
      y:{title:{display:true, text:'kWh'}, grid:{color:gridColor}}
    }
  }
});

// ── Monthly chart ────────────────────────────────────────────────────────────
new Chart(document.getElementById('monthlyChart').getContext('2d'), {
  type: 'bar',
  data: {
    labels: d.monthly.map(function(m){ return m.label; }),
    datasets: [{
      label:'Avg Import kWh/day',
      data: d.monthly.map(function(m){ return m.avgKwh; }),
      backgroundColor:'rgba(78,205,196,0.7)', borderColor:'#4ecdc4', borderWidth:1
    }]
  },
  options:{
    responsive:true, maintainAspectRatio:true,
    plugins:{legend:{display:false}},
    scales:{
      x:{ticks:{maxRotation:45}, grid:{color:gridColor}},
      y:{title:{display:true, text:'kWh/day'}, grid:{color:gridColor}}
    }
  }
});

// ── Weekly chart ─────────────────────────────────────────────────────────────
const weekendDays = ['Sat','Sun'];
new Chart(document.getElementById('weeklyChart').getContext('2d'), {
  type: 'bar',
  data: {
    labels: d.weekly.map(function(w){ return w.day; }),
    datasets: [{
      label:'Avg Import kWh/day',
      data: d.weekly.map(function(w){ return w.avgKwh; }),
      backgroundColor: d.weekly.map(function(w){
        return weekendDays.indexOf(w.day) >= 0 ? 'rgba(150,206,180,0.7)' : 'rgba(78,205,196,0.7)';
      }),
      borderColor: d.weekly.map(function(w){
        return weekendDays.indexOf(w.day) >= 0 ? '#96ceb4' : '#4ecdc4';
      }),
      borderWidth:1
    }]
  },
  options:{
    responsive:true, maintainAspectRatio:true,
    plugins:{legend:{display:false}},
    scales:{
      x:{grid:{color:gridColor}},
      y:{title:{display:true, text:'kWh/day'}, grid:{color:gridColor}}
    }
  }
});

// ── Cost chart (if tariff data present) ─────────────────────────────────────
const hasCost = d.daily.some(function(r){ return r.c != null; });
if (hasCost) {
  new Chart(document.getElementById('costChart').getContext('2d'), {
    type: 'line',
    data: {
      labels: dates,
      datasets: [
        {label:'Daily Cost (€)', data:d.daily.map(function(r){ return r.c; }),
         borderColor:'#ffd93d', backgroundColor:'rgba(255,217,61,0.08)',
         borderWidth:1.5, pointRadius:0, tension:0.3, fill:true},
        {label:'Export Credit (€)', data:d.daily.map(function(r){ return r.xc; }),
         borderColor:'#6bcb77', borderWidth:1, pointRadius:0, tension:0.3}
      ]
    },
    options:{
      responsive:true, maintainAspectRatio:true,
      plugins:{legend:{labels:{boxWidth:12}}},
      scales:{
        x:{ticks:{maxTicksLimit:12, maxRotation:0}, grid:{color:gridColor}},
        y:{title:{display:true, text:'€'}, grid:{color:gridColor}}
      }
    }
  });
} else {
  document.getElementById('costSection').style.display = 'none';
}

// ── Bill reconciliation ───────────────────────────────────────────────────────
const reconSec = document.getElementById('reconciliationSection');
if (d.reconciliation) {
  const r = d.reconciliation;
  const fmtDiff = function(pct) {
    const s = Number(pct).toFixed(1);
    return Number(pct) >= 0 ? '+' + s + '%' : s + '%';
  };
  reconSec.innerHTML = '<h2>Bill Reconciliation (' + r.periodStart + ' \u2192 ' + r.periodEnd + ')</h2>'
    + '<div class="stats-grid">'
    + '<div class="stat-box"><div class="stat-label">Billed kWh</div><div class="stat-value">'
    +   Number(r.billedKwh).toLocaleString('en-IE',{maximumFractionDigits:0})
    +   '<span class="stat-unit">kWh</span></div></div>'
    + '<div class="stat-box"><div class="stat-label">Calculated kWh</div><div class="stat-value">'
    +   Number(r.calculatedKwh).toLocaleString('en-IE',{maximumFractionDigits:0})
    +   '<span class="stat-unit">kWh &nbsp;' + fmtDiff(r.kwhDiffPct) + '</span></div></div>'
    + '<div class="stat-box"><div class="stat-label">Billed Amount</div><div class="stat-value">'
    +   '\u20ac' + Number(r.billedAmountEur).toFixed(2) + '</div></div>'
    + '<div class="stat-box"><div class="stat-label">Calculated Amount</div><div class="stat-value">'
    +   '\u20ac' + Number(r.calculatedAmountEur).toFixed(2)
    +   '<span class="stat-unit">&nbsp;' + fmtDiff(r.amountDiffPct) + '</span></div></div>'
    + '</div>';
}

// ── TOU breakdown ────────────────────────────────────────────────────────────
const touSec = document.getElementById('touSection');
if (d.tou) {
  const t = d.tou;
  const fmt = function(v) { return '\u20ac' + Number(v).toFixed(2); };
  touSec.innerHTML = '<h2>TOU Breakdown (' + t.periodStart + ' \u2192 ' + t.periodEnd + ')</h2>'
    + '<div class="stats-grid">'
    + '<div class="stat-box"><div class="stat-label">Night</div>'
    +   '<div class="stat-value">' + Number(t.nightKwh).toFixed(1) + '<span class="stat-unit"> kWh</span></div>'
    +   '<div class="stat-label">\u20ac' + Number(t.nightRate).toFixed(4) + '/kWh &nbsp;&mdash;&nbsp; ' + fmt(t.nightCost) + ' inc. VAT</div></div>'
    + '<div class="stat-box"><div class="stat-label">Day</div>'
    +   '<div class="stat-value">' + Number(t.dayKwh).toFixed(1) + '<span class="stat-unit"> kWh</span></div>'
    +   '<div class="stat-label">\u20ac' + Number(t.dayRate).toFixed(4) + '/kWh &nbsp;&mdash;&nbsp; ' + fmt(t.dayCost) + ' inc. VAT</div></div>'
    + '<div class="stat-box"><div class="stat-label">Peak</div>'
    +   '<div class="stat-value">' + Number(t.peakKwh).toFixed(1) + '<span class="stat-unit"> kWh</span></div>'
    +   '<div class="stat-label">\u20ac' + Number(t.peakRate).toFixed(4) + '/kWh &nbsp;&mdash;&nbsp; ' + fmt(t.peakCost) + ' inc. VAT</div></div>'
    + '<div class="stat-box highlight"><div class="stat-label">Night Saving vs Day Rate</div>'
    +   '<div class="stat-value">' + fmt(t.nightSavingVsDayRate) + '<span class="stat-unit"> inc. VAT</span></div></div>'
    + '</div>';
}

// ── Anomalies table ───────────────────────────────────────────────────────────
const anomSec = document.getElementById('anomaliesSection');
if (d.anomalies.length === 0) {
  anomSec.innerHTML = '<p class="no-data">(none detected)</p>';
} else {
  let rows = '';
  for (const a of d.anomalies) {
    const dev  = (Number(a.importKwh) - Number(a.rollingMean)).toFixed(1);
    const sign = Number(dev) > 0 ? '+' : '';
    rows += '<tr class="anomaly-row">'
      + '<td>' + a.date + '</td>'
      + '<td>' + Number(a.importKwh).toFixed(1) + '</td>'
      + '<td>' + Number(a.zScore).toFixed(2) + '</td>'
      + '<td>' + Number(a.rollingMean).toFixed(1) + '</td>'
      + '<td>' + sign + dev + '</td>'
      + '</tr>';
  }
  anomSec.innerHTML = '<table><thead><tr>'
    + '<th>Date</th><th>Import kWh</th><th>Z-Score</th>'
    + '<th>Rolling Mean (kWh)</th><th>Deviation</th>'
    + '</tr></thead><tbody>' + rows + '</tbody></table>';
}
</script>
</body>
</html>
""";
}
