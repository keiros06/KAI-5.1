namespace SurroundStudio.Core;

public sealed record GraphicEqBand(string Key, int FrequencyHz, string DisplayName);

/// <summary>
/// The built-in equalizer is intentionally independent from per-speaker REW imports.
/// It is a global tonal control applied once to the final output bus.
/// </summary>
public static class GraphicEqualizer
{
    public const double MinimumGainDb = -12.0;
    public const double MaximumGainDb = 12.0;

    public static IReadOnlyList<GraphicEqBand> Bands { get; } = new[]
    {
        new GraphicEqBand("31", 31, "31"),
        new GraphicEqBand("62", 62, "62"),
        new GraphicEqBand("125", 125, "125"),
        new GraphicEqBand("250", 250, "250"),
        new GraphicEqBand("500", 500, "500"),
        new GraphicEqBand("1000", 1000, "1k"),
        new GraphicEqBand("2000", 2000, "2k"),
        new GraphicEqBand("4000", 4000, "4k"),
        new GraphicEqBand("8000", 8000, "8k"),
        new GraphicEqBand("16000", 16000, "16k")
    };

    public static IReadOnlyCollection<string> PresetNames => Presets.Keys.ToArray();

    private static readonly IReadOnlyDictionary<string, double[]> Presets =
        new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["flat"] = new[] { 0d, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            ["warm"] = new[] { 2.5, 2, 1.2, 0.7, 0, -0.4, -0.5, 0, 0.5, 0.5 },
            ["vocal"] = new[] { -1.5, -1, -0.5, 0, 1, 2, 2.2, 1.2, 0, -0.5 },
            ["detail"] = new[] { -1, -0.5, 0, -0.3, 0, 0.8, 1.5, 2, 2.2, 1.5 },
            ["bass"] = new[] { 4, 3, 2, 1, 0, -0.5, -0.5, 0, 0, 0 },
            // Deliberately moderate starting points: enough character for one-click
            // listening while keeping the APO safety limiter useful headroom.
            ["rock"] = new[] { 2d, 1.5, 0.5, -0.5, -0.5, 0.5, 1.5, 2.2, 2, 1 },
            ["hiphop"] = new[] { 4d, 3.5, 2, 0.5, -0.5, -0.5, 0, 1, 1.5, 1 },
            ["rnb"] = new[] { 3d, 2.5, 1.5, 0.5, 0, 0.5, 1.2, 1.2, 0.8, 0.5 }
        };

    public static Dictionary<string, double> CreateFlat() => FromPreset("flat");

    public static Dictionary<string, double> FromPreset(string name)
    {
        var values = Presets.TryGetValue(name, out var preset) ? preset : Presets["flat"];
        return Bands
            .Select((band, index) => (band.Key, Gain: values[index]))
            .ToDictionary(item => item.Key, item => item.Gain, StringComparer.OrdinalIgnoreCase);
    }
}
