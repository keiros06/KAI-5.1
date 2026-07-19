namespace SurroundStudio.Core;

public sealed record MixProfile(
    string Name,
    bool UpmixEnabled,
    double HeadroomDb,
    double FrontLevelDb,
    double CenterLevelDb,
    double SurroundLevelDb,
    double LfeLevelDb,
    double SurroundSeparation,
    double SurroundDelayMs,
    double CenterHighPassHz,
    double CenterLowPassHz,
    double SurroundHighPassHz,
    double SurroundLowPassHz);

public static class PresetCatalog
{
    private static readonly IReadOnlyDictionary<string, MixProfile> Presets =
        new Dictionary<string, MixProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["jetaudio"] = new(
                "jetaudio", true, 0, 0, -7.0, -4.0, -6.5, 0.88, 12, 120, 8000, 130, 8500),
            ["reference"] = new(
                "reference", true, 0, 0, -8.5, -6.5, -9.0, 0.84, 10, 130, 7500, 140, 8500),
            ["immersive"] = new(
                "immersive", true, 0, 0, -6.5, -4.5, -7.0, 0.68, 13, 120, 8000, 120, 9000),
            ["club"] = new(
                "club", true, 0, 0, -9.0, -3.0, -4.5, 0.52, 16, 140, 7000, 100, 10000),
            ["stereo"] = new(
                "stereo", false, 0, 0, -24, -24, -24, 1.0, 0, 120, 8000, 120, 9000),
            ["native51"] = new(
                "native51", false, 0, 0, 0, 0, 0, 1.0, 0, 40, 20000, 40, 20000)
        };

    public static IReadOnlyCollection<string> Names => Presets.Keys.ToArray();

    public static bool Contains(string? name) => !string.IsNullOrWhiteSpace(name) && Presets.ContainsKey(name);

    public static MixProfile Get(string name) => Presets.TryGetValue(name, out var preset)
        ? preset
        : Presets["immersive"];

    public static StudioSettings Apply(StudioSettings settings, string name)
    {
        var preset = Get(name);
        settings.PresetName = preset.Name;
        settings.UpmixEnabled = preset.UpmixEnabled;
        settings.HeadroomDb = preset.HeadroomDb;
        settings.FrontLevelDb = preset.FrontLevelDb;
        settings.CenterLevelDb = preset.CenterLevelDb;
        settings.SurroundLevelDb = preset.SurroundLevelDb;
        settings.LfeLevelDb = preset.LfeLevelDb;
        settings.SurroundSeparation = preset.SurroundSeparation;
        settings.SurroundDelayMs = preset.SurroundDelayMs;
        settings.CenterHighPassHz = preset.CenterHighPassHz;
        settings.CenterLowPassHz = preset.CenterLowPassHz;
        settings.SurroundHighPassHz = preset.SurroundHighPassHz;
        settings.SurroundLowPassHz = preset.SurroundLowPassHz;
        return SettingsSanitizer.Sanitize(settings);
    }

    public static MixProfile Resolve(StudioSettings settings, PlaybackMetadata playback, out string effectiveName)
    {
        var matchingRule = settings.Rules.FirstOrDefault(rule => Matches(rule, playback));
        if (matchingRule is not null)
        {
            effectiveName = matchingRule.PresetName;
            return Get(effectiveName);
        }

        effectiveName = settings.PresetName;
        return new MixProfile(
            settings.PresetName,
            settings.UpmixEnabled,
            settings.HeadroomDb,
            settings.FrontLevelDb,
            settings.CenterLevelDb,
            settings.SurroundLevelDb,
            settings.LfeLevelDb,
            settings.SurroundSeparation,
            settings.SurroundDelayMs,
            settings.CenterHighPassHz,
            settings.CenterLowPassHz,
            settings.SurroundHighPassHz,
            settings.SurroundLowPassHz);
    }

    private static bool Matches(TrackRule rule, PlaybackMetadata playback)
    {
        if (!rule.Enabled)
        {
            return false;
        }

        var hasCondition = false;
        if (!string.IsNullOrWhiteSpace(rule.DomainContains))
        {
            hasCondition = true;
            if (!ContainsText(playback.Domain, rule.DomainContains))
            {
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(rule.ArtistContains))
        {
            hasCondition = true;
            if (!ContainsText(playback.Artist, rule.ArtistContains))
            {
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(rule.TitleContains))
        {
            hasCondition = true;
            if (!ContainsText(playback.Title, rule.TitleContains))
            {
                return false;
            }
        }

        return hasCondition;
    }

    private static bool ContainsText(string source, string pattern) =>
        source.Contains(pattern, StringComparison.OrdinalIgnoreCase);
}
