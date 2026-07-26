using System.Text.Json.Serialization;

namespace SurroundStudio.Core;

public sealed class StudioSettings
{
    public int SchemaVersion { get; set; } = 6;
    public bool Enabled { get; set; }
    public bool AutoSwitch { get; set; } = true;
    public bool UpmixEnabled { get; set; } = true;
    public bool CalibrationEnabled { get; set; } = true;
    public bool BassManagementEnabled { get; set; }
    public bool GraphicEqEnabled { get; set; }
    public string PresetName { get; set; } = "jetaudio";
    public string ChannelLayout { get; set; } = "auto";
    public double HeadroomDb { get; set; }
    public double MasterGainDb { get; set; }
    public double FrontLevelDb { get; set; }
    public double CenterLevelDb { get; set; } = -6.5;
    public double SurroundLevelDb { get; set; } = -4.5;
    public double RearOutputGainDb { get; set; }
    public double LfeLevelDb { get; set; } = -7.0;
    public double SurroundSeparation { get; set; } = 0.68;
    public double SurroundDelayMs { get; set; } = 13.0;
    public double CenterHighPassHz { get; set; } = 120.0;
    public double CenterLowPassHz { get; set; } = 8000.0;
    public double SurroundHighPassHz { get; set; } = 120.0;
    public double SurroundLowPassHz { get; set; } = 9000.0;
    public double FrontCrossoverHz { get; set; } = 60.0;
    public double CenterCrossoverHz { get; set; } = 80.0;
    public double SurroundCrossoverHz { get; set; } = 90.0;
    public double LfeLowPassHz { get; set; } = 120.0;
    public List<string> AllowedDomains { get; set; } = new()
    {
        "music.yandex.ru",
        "music.youtube.com",
        "www.youtube.com",
        "open.spotify.com",
        "soundcloud.com",
        "vk.com"
    };
    public Dictionary<string, ChannelCalibration> Channels { get; set; } = ChannelCalibration.CreateDefaults();
    public Dictionary<string, string> EqIncludes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, double> GraphicEqGainsDb { get; set; } = GraphicEqualizer.CreateFlat();
    public Dictionary<string, Dictionary<string, double>> CustomGraphicEqPresets { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
    public List<TrackRule> Rules { get; set; } = new();
}

public sealed class ChannelCalibration
{
    public double TrimDb { get; set; }
    public double DistanceMeters { get; set; } = 2.5;

    public static Dictionary<string, ChannelCalibration> CreateDefaults() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["FL"] = new(),
        ["FR"] = new(),
        ["C"] = new(),
        ["SUB"] = new(),
        ["RL"] = new(),
        ["RR"] = new()
    };
}

public sealed class TrackRule
{
    public bool Enabled { get; set; } = true;
    public string DomainContains { get; set; } = string.Empty;
    public string ArtistContains { get; set; } = string.Empty;
    public string TitleContains { get; set; } = string.Empty;
    public string PresetName { get; set; } = "immersive";
}

public sealed class PlaybackMetadata
{
    public string Domain { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public bool Playing { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class StudioState
{
    public StudioSettings Settings { get; set; } = new();
    public PlaybackMetadata Playback { get; set; } = new();
    public bool ExtensionConnected { get; set; }
    public bool EffectiveActive { get; set; }
    public string EffectivePreset { get; set; } = "bypass";
    public string LastError { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class DiagnosticReport
{
    public string ApoInstallPath { get; set; } = string.Empty;
    public string ApoConfigPath { get; set; } = string.Empty;
    public bool ApoInstalled { get; set; }
    public bool StudioIncludeInstalled { get; set; }
    public bool PeaceIncludeMissing { get; set; }
    public bool NativeHostRegistered { get; set; }
    public string DefaultEndpointId { get; set; } = string.Empty;
    public int MeterChannelCount { get; set; }
    public string MeterError { get; set; } = string.Empty;
    public List<EndpointDiagnostic> Endpoints { get; set; } = new();
}

public sealed class EndpointDiagnostic
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DriverName { get; set; } = string.Empty;
    public int State { get; set; }
    public int Channels { get; set; }
    public int SampleRate { get; set; }
    public int ChannelMask { get; set; }
    public bool EqualizerApoAttached { get; set; }
    public bool PreMixApoAttached { get; set; }
    public bool PostMixApoAttached { get; set; }
    public bool IsDefault { get; set; }

    [JsonIgnore]
    public bool IsUsableSurround => State == 1 && Channels >= 6;
}

public sealed record ApoBuildResult(string Text, bool EffectiveActive, string EffectivePreset);

public static class SettingsSanitizer
{
    private static readonly string[] ChannelKeys = { "FL", "FR", "C", "SUB", "RL", "RR" };

    public static StudioSettings Sanitize(StudioSettings? value)
    {
        var settings = value ?? new StudioSettings();
        var previousSchema = settings.SchemaVersion;
        settings.SchemaVersion = 6;
        settings.PresetName = PresetCatalog.Contains(settings.PresetName) ? settings.PresetName : "immersive";
        settings.ChannelLayout = previousSchema < 2
            ? "auto"
            : settings.ChannelLayout is "rear" or "side" ? settings.ChannelLayout : "auto";
        if (previousSchema < 3)
        {
            // Earlier presets applied a permanent -5…-10 dB pad. The matrix
            // already calculates the exact safety attenuation, so migrate to
            // unity loudness while preserving channel balance and EQ.
            settings.HeadroomDb = 0;
            settings.MasterGainDb = 0;
        }
        if (previousSchema < 4)
        {
            settings.LfeLowPassHz = 120;
        }
        if (previousSchema < 6)
        {
            settings.RearOutputGainDb = 0;
        }
        settings.HeadroomDb = Clamp(settings.HeadroomDb, -18, 0, 0);
        settings.MasterGainDb = Clamp(settings.MasterGainDb, -18, 0, 0);
        settings.FrontLevelDb = Clamp(settings.FrontLevelDb, -18, 0, 0);
        settings.CenterLevelDb = Clamp(settings.CenterLevelDb, -24, 0, -6.5);
        settings.SurroundLevelDb = Clamp(settings.SurroundLevelDb, -24, 0, -4.5);
        settings.RearOutputGainDb = Clamp(settings.RearOutputGainDb, 0, 3, 0);
        settings.LfeLevelDb = Clamp(settings.LfeLevelDb, -24, 0, -7);
        // Channel levels are a relative balance. Keep the loudest channel at
        // unity so lowering every slider cannot accidentally mute the system;
        // MasterGainDb remains the explicit whole-system attenuation control.
        var highestChannelLevel = Math.Max(
            Math.Max(settings.FrontLevelDb, settings.CenterLevelDb),
            Math.Max(settings.SurroundLevelDb, settings.LfeLevelDb));
        if (highestChannelLevel < 0)
        {
            settings.FrontLevelDb -= highestChannelLevel;
            settings.CenterLevelDb -= highestChannelLevel;
            settings.SurroundLevelDb -= highestChannelLevel;
            settings.LfeLevelDb -= highestChannelLevel;
        }
        settings.SurroundSeparation = Clamp(settings.SurroundSeparation, 0, 1, 0.68);
        settings.SurroundDelayMs = Clamp(settings.SurroundDelayMs, 0, 35, 13);
        settings.CenterHighPassHz = Clamp(settings.CenterHighPassHz, 40, 500, 120);
        settings.CenterLowPassHz = Clamp(settings.CenterLowPassHz, 1000, 20000, 8000);
        settings.SurroundHighPassHz = Clamp(settings.SurroundHighPassHz, 40, 500, 120);
        settings.SurroundLowPassHz = Clamp(settings.SurroundLowPassHz, 1000, 20000, 9000);
        settings.FrontCrossoverHz = Clamp(settings.FrontCrossoverHz, 20, 250, 60);
        settings.CenterCrossoverHz = Clamp(settings.CenterCrossoverHz, 20, 250, 80);
        settings.SurroundCrossoverHz = Clamp(settings.SurroundCrossoverHz, 20, 250, 90);
        settings.LfeLowPassHz = Clamp(settings.LfeLowPassHz, 40, 250, 120);

        settings.GraphicEqGainsDb ??= GraphicEqualizer.CreateFlat();
        settings.GraphicEqGainsDb = GraphicEqualizer.Bands.ToDictionary(
            band => band.Key,
            band => settings.GraphicEqGainsDb.TryGetValue(band.Key, out var gain)
                ? Clamp(gain, GraphicEqualizer.MinimumGainDb, GraphicEqualizer.MaximumGainDb, 0)
                : 0,
            StringComparer.OrdinalIgnoreCase);
        settings.CustomGraphicEqPresets = SanitizeCustomGraphicEqPresets(settings.CustomGraphicEqPresets);

        settings.AllowedDomains = (settings.AllowedDomains ?? new List<string>())
            .Select(NormalizeDomain)
            .Where(domain => domain.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(100)
            .ToList();

        if (settings.AllowedDomains.Count == 0)
        {
            settings.AllowedDomains = new StudioSettings().AllowedDomains;
        }

        settings.Channels ??= ChannelCalibration.CreateDefaults();
        foreach (var key in ChannelKeys)
        {
            if (!settings.Channels.TryGetValue(key, out var channel) || channel is null)
            {
                channel = new ChannelCalibration();
                settings.Channels[key] = channel;
            }

            channel.TrimDb = Clamp(channel.TrimDb, -15, 6, 0);
            channel.DistanceMeters = Clamp(channel.DistanceMeters, 0.1, 30, 2.5);
        }

        settings.EqIncludes = (settings.EqIncludes ?? new Dictionary<string, string>())
            .Where(item => ChannelKeys.Contains(item.Key, StringComparer.OrdinalIgnoreCase))
            .Where(item => !string.IsNullOrWhiteSpace(item.Value))
            .ToDictionary(item => item.Key.ToUpperInvariant(), item => item.Value.Trim(), StringComparer.OrdinalIgnoreCase);

        settings.Rules = (settings.Rules ?? new List<TrackRule>())
            .Where(rule => rule is not null)
            .Take(100)
            .Select(rule => new TrackRule
            {
                Enabled = rule.Enabled,
                DomainContains = Limit(rule.DomainContains, 120),
                ArtistContains = Limit(rule.ArtistContains, 160),
                TitleContains = Limit(rule.TitleContains, 200),
                PresetName = PresetCatalog.Contains(rule.PresetName) ? rule.PresetName : "immersive"
            })
            .ToList();

        return settings;
    }

    private static string NormalizeDomain(string? value)
    {
        var domain = (value ?? string.Empty).Trim().ToLowerInvariant();
        domain = domain.Replace("https://", string.Empty).Replace("http://", string.Empty);
        var slash = domain.IndexOf('/');
        return slash >= 0 ? domain[..slash] : domain;
    }

    private static string Limit(string? value, int maxLength)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private static Dictionary<string, Dictionary<string, double>> SanitizeCustomGraphicEqPresets(
        IReadOnlyDictionary<string, Dictionary<string, double>>? source)
    {
        var result = new Dictionary<string, Dictionary<string, double>>(StringComparer.OrdinalIgnoreCase);
        if (source is null)
        {
            return result;
        }

        foreach (var item in source)
        {
            var name = item.Key?.Trim() ?? string.Empty;
            if (name.Length == 0 || item.Value is null)
            {
                continue;
            }
            if (name.Length > 32)
            {
                name = name[..32];
            }
            result[name] = GraphicEqualizer.Bands.ToDictionary(
                band => band.Key,
                band => item.Value.TryGetValue(band.Key, out var gain)
                    ? Clamp(gain, GraphicEqualizer.MinimumGainDb, GraphicEqualizer.MaximumGainDb, 0)
                    : 0,
                StringComparer.OrdinalIgnoreCase);
            if (result.Count == 20)
            {
                break;
            }
        }
        return result;
    }
    private static double Clamp(double value, double min, double max, double fallback)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return fallback;
        }

        return Math.Clamp(value, min, max);
    }
}
