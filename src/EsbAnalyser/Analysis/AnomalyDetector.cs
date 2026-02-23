using EsbAnalyser.Models;

namespace EsbAnalyser.Analysis;

static class AnomalyDetector
{
    private const int WindowSize = 30;

    public static IReadOnlyList<AnomalyDay> Detect(IReadOnlyList<DailyUsage> usages, double threshold)
    {
        var sorted   = usages.OrderBy(u => u.Date).ToList();
        var anomalies = new List<AnomalyDay>();

        for (var i = 1; i < sorted.Count; i++)
        {
            var windowStart = Math.Max(0, i - WindowSize);
            var window      = sorted.Skip(windowStart).Take(i - windowStart)
                                    .Select(u => (double)u.ImportKwh)
                                    .ToList();

            if (window.Count < 2) continue;

            var mean     = window.Average();
            var variance = window.Average(x => (x - mean) * (x - mean));
            var stddev   = Math.Sqrt(variance);

            if (stddev == 0) continue;

            var value  = (double)sorted[i].ImportKwh;
            var zScore = (value - mean) / stddev;

            if (Math.Abs(zScore) > threshold)
                anomalies.Add(new AnomalyDay(sorted[i], zScore, mean));
        }

        return anomalies;
    }
}
