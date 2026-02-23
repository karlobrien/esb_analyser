using System.Globalization;
using EsbAnalyser.Models;

namespace EsbAnalyser;

static class CsvParser
{
    public static IReadOnlyList<MeterReading> Parse(string filePath)
    {
        var readings = new List<MeterReading>();

        using var reader = new StreamReader(filePath);
        reader.ReadLine(); // skip header

        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            var cols = line.Split(',');
            if (cols.Length < 5) continue;

            var readValueStr = cols[2].Trim();
            var readTypeStr  = cols[3].Trim();
            var dateStr      = cols[4].Trim();

            if (!decimal.TryParse(readValueStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var readValue))
                continue;

            if (!DateTime.TryParseExact(dateStr, "dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var dt))
                continue;

            var readType = readTypeStr switch
            {
                "24 Hr Active Import Register (kWh)" => (ReadType?)ReadType.Import,
                "24 Hr Active Export Register (kWh)" => (ReadType?)ReadType.Export,
                _ => null
            };

            if (readType is null) continue;

            readings.Add(new MeterReading(DateOnly.FromDateTime(dt), readValue, readType.Value));
        }

        return readings;
    }
}
