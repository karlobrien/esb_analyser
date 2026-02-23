using EsbAnalyser.Models;

namespace EsbAnalyser;

static class UsageBuilder
{
    public static IReadOnlyList<DailyUsage> Build(IReadOnlyList<MeterReading> readings)
    {
        var imports = readings.Where(r => r.Type == ReadType.Import).OrderBy(r => r.Date).ToList();
        var exports = readings.Where(r => r.Type == ReadType.Export).OrderBy(r => r.Date).ToList();

        var importDeltas = ComputeDeltas(imports);
        var exportDeltas = ComputeDeltas(exports);

        var exportByDate = exportDeltas.ToDictionary(e => e.Date, e => e.Delta);

        return importDeltas
            .Select(i => new DailyUsage(i.Date, i.Delta, exportByDate.GetValueOrDefault(i.Date, 0m)))
            .OrderBy(d => d.Date)
            .ToList();
    }

    static IReadOnlyList<(DateOnly Date, decimal Delta)> ComputeDeltas(List<MeterReading> sorted)
    {
        var deltas = new List<(DateOnly, decimal)>();

        for (var i = 1; i < sorted.Count; i++)
        {
            var delta = sorted[i].ReadValue - sorted[i - 1].ReadValue;
            // Skip negative deltas (meter reset or data error) and zero deltas
            if (delta > 0)
                deltas.Add((sorted[i].Date, delta));
        }

        return deltas;
    }
}
