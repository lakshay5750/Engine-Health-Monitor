using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace EngineMonitor;

public record LoadedData(Dictionary<int, List<Reading>> Engines, List<string> Sensors);

/// <summary>
/// Reads a CSV with a header (needs "unit", "cycle" and sensor columns s1, s2, ...)
/// or a raw NASA C-MAPSS .txt file (no header, space separated).
/// </summary>
public static class DataLoader
{
    private static readonly string[] RawColumns =
        new[] { "unit", "cycle", "setting1", "setting2", "setting3" }
        .Concat(Enumerable.Range(1, 21).Select(i => $"s{i}")).ToArray();

    private static string[] Split(string line) =>
        line.Split(new[] { ',', ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries);

    public static LoadedData Load(string path)
    {
        var lines = File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count < 2) throw new InvalidDataException("The file has no data rows.");

        bool hasHeader = lines[0].Any(char.IsLetter);
        string[] columns = hasHeader ? Split(lines[0]).Select(c => c.Trim().ToLowerInvariant()).ToArray() : RawColumns;
        int firstRow = hasHeader ? 1 : 0;

        int unitIdx = Array.IndexOf(columns, "unit");
        int cycleIdx = Array.IndexOf(columns, "cycle");
        if (unitIdx < 0 || cycleIdx < 0)
            throw new InvalidDataException("The file needs 'unit' and 'cycle' columns.");

        var sensorCols = columns
            .Select((name, index) => (name, index))
            .Where(c => Regex.IsMatch(c.name, @"^s\d+$"))
            .ToList();
        if (sensorCols.Count == 0)
            throw new InvalidDataException("No sensor columns found (expected s1, s2, ...).");

        var engines = new Dictionary<int, List<Reading>>();
        for (int i = firstRow; i < lines.Count; i++)
        {
            var parts = Split(lines[i]);
            try
            {
                int unit = (int)double.Parse(parts[unitIdx], CultureInfo.InvariantCulture);
                int cycle = (int)double.Parse(parts[cycleIdx], CultureInfo.InvariantCulture);
                var sensors = sensorCols.ToDictionary(
                    c => c.name, c => double.Parse(parts[c.index], CultureInfo.InvariantCulture));

                if (!engines.TryGetValue(unit, out var list))
                    engines[unit] = list = new List<Reading>();
                list.Add(new Reading(cycle, sensors));
            }
            catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException)
            {
                throw new InvalidDataException($"Could not read line {i + 1}: {lines[i]}");
            }
        }

        foreach (var list in engines.Values) list.Sort((a, b) => a.Cycle.CompareTo(b.Cycle));
        return new LoadedData(engines, sensorCols.Select(c => c.name).ToList());
    }
}
