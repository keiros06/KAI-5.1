using System.Globalization;
using System.Text.RegularExpressions;
using System.Text.Json;
using SurroundStudio.Core;

if (args.Contains("--live-diagnostics", StringComparer.OrdinalIgnoreCase))
{
    Console.WriteLine(JsonSerializer.Serialize(
        DiagnosticsService.GetReport(),
        new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Contains("--set-rear-layout", StringComparer.OrdinalIgnoreCase))
{
    var controller = new StudioController();
    var settings = controller.GetState().Settings;
    settings.ChannelLayout = "rear";
    var repaired = controller.SaveSettings(settings);
    Console.WriteLine($"live-layout-repair: {repaired.Settings.ChannelLayout}; active={repaired.EffectiveActive}");
    return;
}

var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var smokeRoot = Path.Combine(projectRoot, ".core-smoke");
if (!smokeRoot.StartsWith(projectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Refusing to clean outside the project.");
}
if (Directory.Exists(smokeRoot))
{
    Directory.Delete(smokeRoot, true);
}
var apoRoot = Path.Combine(smokeRoot, "apo");
Directory.CreateDirectory(apoRoot);
Environment.SetEnvironmentVariable("SURROUND_STUDIO_LOCAL_ROOT", Path.Combine(smokeRoot, "local"));
Environment.SetEnvironmentVariable("SURROUND_STUDIO_APO_CONFIG_PATH", apoRoot);
Environment.SetEnvironmentVariable("SURROUND_STUDIO_APO_INSTALL_PATH", smokeRoot);

try
{
    TestLegacyPlaybackUrlMigration();
    TestOversizedStateIsRejected();
    TestPresetConfigs();
    TestSpatialRearOutputGain();
    TestRelativeBalanceNormalization();
    TestSafetyLimiter();
    TestGraphicEqualizer();
    TestEqualizerImport();
    TestResetSettings();
    Console.WriteLine("core-smoke: ok");
}
finally
{
    if (Directory.Exists(smokeRoot))
    {
        Directory.Delete(smokeRoot, true);
    }
}

void TestLegacyPlaybackUrlMigration()
{
    Directory.CreateDirectory(AppPaths.LocalRoot);
    var legacy = new StudioState
    {
        Settings = new StudioSettings { SchemaVersion = 1, ChannelLayout = "side" },
        Playback = new PlaybackMetadata
        {
            Domain = " MUSIC.YANDEX.RU ",
            Url = "https://music.yandex.ru/album/42?secret=1",
            Title = " Legacy track ",
            Artist = " Artist ",
            Album = " Album ",
            Playing = true
        }
    };
    File.WriteAllText(AppPaths.StatePath, JsonSerializer.Serialize(legacy, StateStore.JsonOptions));

    var store = new StateStore();
    var migrated = store.Read();
    Assert(migrated.Playback.Url.Length == 0, "legacy playback URL survived StateStore.Read");
    Assert(migrated.Playback.Domain == "music.yandex.ru", "legacy playback domain was not sanitized");
    Assert(migrated.Settings.SchemaVersion == 6 && migrated.Settings.ChannelLayout == "auto",
        "legacy side/rear selection was not migrated to automatic endpoint layout");
    Assert(migrated.Settings.HeadroomDb == 0 && migrated.Settings.MasterGainDb == 0,
        "legacy permanent loudness pad was not migrated to unity");
    Assert(!migrated.Settings.GraphicEqEnabled &&
           migrated.Settings.GraphicEqGainsDb.Count == GraphicEqualizer.Bands.Count &&
           migrated.Settings.GraphicEqGainsDb.Values.All(gain => gain == 0),
        "legacy state did not receive a safe, disabled flat graphic EQ");

    var persisted = JsonSerializer.Deserialize<StudioState>(
        File.ReadAllText(AppPaths.StatePath),
        StateStore.JsonOptions);
    Assert(persisted is not null && persisted.Playback.Url.Length == 0,
        "legacy playback URL was not purged from state.json");

    var written = store.Write(new StudioState
    {
        Playback = new PlaybackMetadata { Url = "https://example.com/private", Title = "Write test" }
    });
    Assert(written.Playback.Url.Length == 0, "playback URL survived StateStore.Write");

    var updated = store.Update(state =>
    {
        state.Playback.Url = "https://example.com/update";
        return state;
    });
    Assert(updated.Playback.Url.Length == 0, "playback URL survived StateStore.Update");
}

void TestRelativeBalanceNormalization()
{
    var normalized = SettingsSanitizer.Sanitize(new StudioSettings
    {
        MasterGainDb = 3,
        FrontLevelDb = -4,
        CenterLevelDb = -7,
        SurroundLevelDb = -2.1,
        LfeLevelDb = -6.5
    });
    Assert(normalized.MasterGainDb == 0, "unsafe positive overall gain survived sanitization");
    Assert(Math.Abs(normalized.FrontLevelDb - -1.9) < 0.001 &&
           Math.Abs(normalized.CenterLevelDb - -4.9) < 0.001 &&
           normalized.SurroundLevelDb == 0 &&
           Math.Abs(normalized.LfeLevelDb - -4.4) < 0.001,
        "relative channel balance was not normalized to a 0 dB maximum");

    normalized.Enabled = true;
    normalized.AutoSwitch = false;
    normalized.UpmixEnabled = true;
    normalized.SurroundSeparation = 0.79;
    var text = ApoConfigGenerator.Build(new StudioState
    {
        Settings = normalized
    }).Text;
    var rear = Regex.Match(text, @"\s(?:RL|SL)=([0-9.]+)\*L\+\-([0-9.]+)\*R", RegexOptions.IgnoreCase);
    Assert(rear.Success, "normalized rear matrix is missing");
    var direct = double.Parse(rear.Groups[1].Value, CultureInfo.InvariantCulture);
    var cross = double.Parse(rear.Groups[2].Value, CultureInfo.InvariantCulture);
    Assert(Math.Abs(direct - 0.4345) < 0.0002 &&
           Math.Abs(cross - 0.3555) < 0.0002 &&
           Math.Abs(direct + cross - 0.79) < 0.0002,
        "Side strength changed the fixed 55/45 Spatial matrix");
}

void TestOversizedStateIsRejected()
{
    Directory.CreateDirectory(AppPaths.LocalRoot);
    File.WriteAllText(AppPaths.StatePath, new string('x', 2 * 1024 * 1024 + 1));
    var state = new StateStore().Read();
    Assert(state.Settings.SchemaVersion == 6 && state.Playback.Title.Length == 0,
        "oversized state file was accepted");
}

void TestPresetConfigs()
{
    foreach (var presetName in PresetCatalog.Names)
    {
        var settings = PresetCatalog.Apply(new StudioSettings
        {
            Enabled = true,
            AutoSwitch = false,
            BassManagementEnabled = true
        }, presetName);
        var state = new StudioState { Settings = settings };
        var text = ApoConfigGenerator.Build(state).Text;
        Assert(text.Contains("Device: all"), presetName + ": missing device reset");
        Assert(text.Contains("Stage: post-mix"), presetName + ": missing post-mix reset");

        if (settings.UpmixEnabled)
        {
            Assert(text.Contains("Stage: pre-mix"), presetName + ": missing pre-mix");
            Assert(text.Contains("outputChannelCount >= 6") && text.Contains("inputChannelCount == 6"),
                presetName + ": browser six-channel stereo container is not handled");
            Assert(text.Contains("Copy: L=") && text.Contains(" LFE="),
                presetName + ": atomic real-channel upmix is missing");
            Assert(!text.Contains("L0") && !text.Contains("R0"),
                presetName + ": obsolete virtual stereo channels remain");
            var ambientRear = presetName is "jetaudio" or "reference";
            Assert(text.Contains("+-") == ambientRear,
                presetName + ": wrong rear ambience mode");
            var rear = Regex.Match(
                text,
                ambientRear
                    ? @"\s(?:RL|SL)=([0-9.]+)\*L\+\-([0-9.]+)\*R"
                    : @"\s(?:RL|SL)=([0-9.]+)\*L\+([0-9.]+)\*R",
                RegexOptions.IgnoreCase);
            Assert(rear.Success, presetName + ": rear coefficients are missing");
            var direct = double.Parse(rear.Groups[1].Value, CultureInfo.InvariantCulture);
            var cross = double.Parse(rear.Groups[2].Value, CultureInfo.InvariantCulture);
            if (ambientRear)
            {
                var total = direct + cross;
                Assert(total > 0 && total <= 1.0001 &&
                       Math.Abs(direct / total - 0.55) < 0.0002 &&
                       Math.Abs(cross / total - 0.45) < 0.0002,
                    presetName + ": fixed 55/45 Spatial matrix drifted");
            }
            else
            {
                Assert(direct > cross && direct + cross >= 0.5 && direct + cross <= 1.0001,
                    presetName + ": rear fill is inaudible or exceeds unity");
            }
            if (presetName == "jetaudio" && settings.BassManagementEnabled)
            {
                Assert(Regex.Matches(text, @"Filter: ON HP Fc 110 Hz").Count == 2 &&
                       !text.Contains("Filter: ON HP Fc 90 Hz") &&
                       !text.Contains("Filter: ON HP Fc 130 Hz"),
                    "jetaudio: fixed 110 Hz Spatial HPF is missing or stacked");
            }
        }
        else
        {
            Assert(!text.Contains("outputChannelCount >= 6"), presetName + ": passthrough preset rematrixes channels");
            if (presetName == "stereo")
            {
                Assert(text.Contains("# STEREO PASSTHROUGH") &&
                       !text.Contains("Preamp:") &&
                       !text.Contains("GraphicEQ:") &&
                       !text.Contains("Include:"),
                    "stereo preset is not a clean processing bypass");
            }
        }
    }

    var rearSettings = PresetCatalog.Apply(new StudioSettings
    {
        Enabled = true,
        AutoSwitch = false,
        ChannelLayout = "rear"
    }, "jetaudio");
    var rearText = ApoConfigGenerator.Build(new StudioState { Settings = rearSettings }).Text;
    Assert(rearText.Contains(" RL=") && rearText.Contains(" RR="), "rear layout does not write RL/RR");
    Assert(!rearText.Contains(" SL=") && !rearText.Contains(" SR="), "rear layout leaks into SL/SR");

    var sideSettings = PresetCatalog.Apply(new StudioSettings
    {
        Enabled = true,
        AutoSwitch = false,
        ChannelLayout = "side"
    }, "jetaudio");
    var sideText = ApoConfigGenerator.Build(new StudioState { Settings = sideSettings }).Text;
    Assert(sideText.Contains(" SL=") && sideText.Contains(" SR="), "side layout does not write SL/SR");
    Assert(!sideText.Contains(" RL=") && !sideText.Contains(" RR="), "side layout leaks into RL/RR");
}

void TestSpatialRearOutputGain()
{
    StudioSettings CreateSettings(double atmosphere, double rearGainDb, bool graphicEqEnabled)
    {
        var value = PresetCatalog.Apply(new StudioSettings
        {
            Enabled = true,
            AutoSwitch = false,
            BassManagementEnabled = true,
            GraphicEqEnabled = graphicEqEnabled
        }, "jetaudio");
        value.SurroundLevelDb = 0;
        value.SurroundSeparation = atmosphere;
        value.RearOutputGainDb = rearGainDb;
        if (graphicEqEnabled)
        {
            value.GraphicEqGainsDb = GraphicEqualizer.FromPreset("rock");
        }
        return value;
    }

    static double SafetyPreamp(string text)
    {
        var match = Regex.Match(text, @"^# Safety-limited preamp:\s*([+-]?\d+(?:\.\d+)?)\s*dB\r?$",
            RegexOptions.Multiline);
        Assert(match.Success, "Spatial safety preamp comment is missing");
        return double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    var gainZeroText = ApoConfigGenerator.Build(new StudioState
    {
        Settings = CreateSettings(0.6309, 0, true)
    }).Text;
    Assert(!gainZeroText.Contains("# Spatial post-matrix rear output gain"),
        "Rear gain 0 dB changed the 1.3.4 DSP output");

    var gainTwoText = ApoConfigGenerator.Build(new StudioState
    {
        Settings = CreateSettings(0.6309, 2, true)
    }).Text;
    Assert(gainTwoText.Contains(
               "# Spatial post-matrix rear output gain: requested 2 dB, applied 2 dB") &&
           gainTwoText.Contains("Channel: RL RR\r\nPreamp: 2 dB"),
        "Atmosphere 63% did not apply the full +2 dB to RL/RR");
    Assert(SafetyPreamp(gainTwoText) == SafetyPreamp(gainZeroText),
        "Rear +2 dB changed the global preamp");

    var gainThreeText = ApoConfigGenerator.Build(new StudioState
    {
        Settings = CreateSettings(0.6309, 3, true)
    }).Text;
    Assert(gainThreeText.Contains(
               "# Spatial post-matrix rear output gain: requested 3 dB, applied 3 dB") &&
           gainThreeText.Contains("Channel: RL RR\r\nPreamp: 3 dB"),
        "Atmosphere 63% did not apply the full +3 dB to RL/RR");
    Assert(SafetyPreamp(gainThreeText) == SafetyPreamp(gainZeroText),
        "Rear +3 dB changed the global preamp despite available rear headroom");

    var fullAtmosphereZeroText = ApoConfigGenerator.Build(new StudioState
    {
        Settings = CreateSettings(1, 0, false)
    }).Text;
    var fullAtmosphereThreeText = ApoConfigGenerator.Build(new StudioState
    {
        Settings = CreateSettings(1, 3, false)
    }).Text;
    Assert(fullAtmosphereThreeText.Contains(
               "# Spatial post-matrix rear output gain: requested 3 dB, applied 0 dB") &&
           !fullAtmosphereThreeText.Contains("Channel: RL RR\r\nPreamp: 3 dB"),
        "Atmosphere 100% did not clamp the unsafe gain on the rear path");
    Assert(SafetyPreamp(fullAtmosphereThreeText) == SafetyPreamp(fullAtmosphereZeroText),
        "Rear safety changed the global preamp at Atmosphere 100%");
    Assert(fullAtmosphereThreeText.Contains("RL=0.55*L+-0.45*R") &&
           fullAtmosphereThreeText.Contains("RR=0.55*R+-0.45*L") &&
           Regex.Matches(fullAtmosphereThreeText, @"Filter: ON HP Fc 110 Hz").Count == 2,
        "Rear safety changed the Spatial 55/45 matrix or 110 Hz HPF");

    var settings = CreateSettings(0.6309, 99, false);
    settings = SettingsSanitizer.Sanitize(settings);
    Assert(settings.RearOutputGainDb == 3, "rear output gain escaped the 0..3 dB limit");

    settings = PresetCatalog.Apply(settings, "immersive");
    var text = ApoConfigGenerator.Build(new StudioState { Settings = settings }).Text;
    Assert(!text.Contains("# Spatial post-matrix rear output gain"),
        "Spatial-only rear output gain leaked into Immersive");

    settings = PresetCatalog.Apply(settings, "reference");
    text = ApoConfigGenerator.Build(new StudioState { Settings = settings }).Text;
    Assert(!text.Contains("# Spatial post-matrix rear output gain"),
        "Spatial-only rear output gain leaked into Reference");
}

void TestSafetyLimiter()
{
    var settings = PresetCatalog.Apply(new StudioSettings
    {
        Enabled = true,
        AutoSwitch = false,
        MasterGainDb = 12
    }, "jetaudio");
    settings.MasterGainDb = 12;
    settings.Channels["RL"].TrimDb = 6;
    var text = ApoConfigGenerator.Build(new StudioState { Settings = settings }).Text;
    var match = Regex.Match(text, @"^Preamp:\s*([+-]?\d+(?:\.\d+)?)\s*dB\s*$", RegexOptions.Multiline);
    Assert(match.Success, "safety preamp missing");
    var applied = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    Assert(applied <= -6, "unsafe positive trim was not limited");
}

void TestGraphicEqualizer()
{
    foreach (var genre in new[] { "rock", "hiphop", "rnb" })
    {
        var curve = GraphicEqualizer.FromPreset(genre);
        Assert(curve.Count == GraphicEqualizer.Bands.Count && curve.Values.Any(value => value != 0),
            genre + ": genre curve is missing or flat");
        Assert(curve.Values.All(value => value is >= -6 and <= 6),
            genre + ": genre curve contains an unsafe extreme boost");
    }

    var custom = new StudioSettings();
    custom.CustomGraphicEqPresets["My preset"] = GraphicEqualizer.FromPreset("rock");
    custom.CustomGraphicEqPresets["My preset"]["31"] = 99;
    custom = SettingsSanitizer.Sanitize(custom);
    Assert(custom.SchemaVersion == 6 && custom.CustomGraphicEqPresets["My preset"]["31"] == GraphicEqualizer.MaximumGainDb,
        "custom graphic EQ preset was not persisted and sanitized");
    var settings = new StudioSettings
    {
        Enabled = true,
        AutoSwitch = false,
        GraphicEqEnabled = true,
        HeadroomDb = 0,
        MasterGainDb = 12
    };
    settings.GraphicEqGainsDb = GraphicEqualizer.FromPreset("bass");
    settings.GraphicEqGainsDb["31"] = 99;
    settings.GraphicEqGainsDb["16000"] = double.NaN;
    settings.EqIncludes["FL"] = @"eq\FL.txt";
    settings = SettingsSanitizer.Sanitize(settings);

    Assert(settings.GraphicEqGainsDb.Count == GraphicEqualizer.Bands.Count,
        "graphic EQ sanitizer did not restore the fixed ten bands");
    Assert(settings.GraphicEqGainsDb["31"] == GraphicEqualizer.MaximumGainDb,
        "graphic EQ sanitizer did not clamp positive gain");
    Assert(settings.GraphicEqGainsDb["16000"] == 0,
        "graphic EQ sanitizer did not replace a non-finite gain");

    var text = ApoConfigGenerator.Build(new StudioState { Settings = settings }).Text;
    Assert(text.Contains("GraphicEQ: 31 12; 62 3; 125 2; 250 1; 500 0; 1000 -0.5; 2000 -0.5; 4000 0; 8000 0; 16000 0"),
        "built-in ten-band GraphicEQ was not emitted in a deterministic order");
    Assert(text.Contains("Include: eq\\FL.txt"), "built-in EQ replaced per-channel Room EQ");

    var preamp = Regex.Match(text, @"^Preamp:\s*([+-]?\d+(?:\.\d+)?)\s*dB\s*$", RegexOptions.Multiline);
    Assert(preamp.Success, "graphic EQ safety preamp missing");
    Assert(double.Parse(preamp.Groups[1].Value, CultureInfo.InvariantCulture) <= -18,
        "graphic EQ boost and imported Room EQ reserve were not included in headroom limiting");

    settings.GraphicEqEnabled = false;
    var disabledText = ApoConfigGenerator.Build(new StudioState { Settings = settings }).Text;
    Assert(!disabledText.Contains("GraphicEQ:"), "disabled graphic EQ leaked into APO config");
}

void TestEqualizerImport()
{
    var controller = new StudioController();
    controller.SaveSettings(new StudioSettings { Enabled = false, AutoSwitch = false });
    var fixtures = Path.Combine(smokeRoot, "fixtures");
    Directory.CreateDirectory(fixtures);
    var valid = Path.Combine(fixtures, "valid.txt");
    File.WriteAllText(valid, "# REW\nPreamp: -2.0 dB\nFilter 1: ON PK Fc 80 Hz Gain 3 dB Q 1.2\n");
    var imported = controller.ImportEqualizer("FL", valid);
    Assert(imported.Settings.EqIncludes["FL"] == @"eq\FL.txt", "valid REW import failed");

    var malicious = Path.Combine(fixtures, "malicious.txt");
    File.WriteAllText(malicious, "Channel: ALL\nPreamp: 20 dB\n");
    AssertThrows<InvalidDataException>(() => controller.ImportEqualizer("FR", malicious),
        "malicious REW directives were accepted");

    var highBoost = Path.Combine(fixtures, "boost.txt");
    File.WriteAllText(highBoost, "Filter 1: ON PK Fc 80 Hz Gain 12 dB Q 1.2\n");
    AssertThrows<InvalidDataException>(() => controller.ImportEqualizer("FR", highBoost),
        "unsafe REW boost was accepted");
}

void TestResetSettings()
{
    var controller = new StudioController();
    var custom = new StudioSettings
    {
        Enabled = true,
        AutoSwitch = false,
        PresetName = "club",
        MasterGainDb = 4,
        GraphicEqEnabled = true
    };
    custom.AllowedDomains = new List<string> { "example.com" };
    custom.EqIncludes["FL"] = @"eq\FL.txt";
    controller.SaveSettings(custom);

    var reset = controller.ResetSettings();
    var defaults = new StudioSettings();
    Assert(reset.Settings.PresetName == defaults.PresetName, "settings reset did not restore the default preset");
    Assert(reset.Settings.MasterGainDb == defaults.MasterGainDb, "settings reset did not restore levels");
    Assert(!reset.Settings.GraphicEqEnabled && reset.Settings.GraphicEqGainsDb.Values.All(value => value == 0),
        "settings reset did not flatten the built-in EQ");
    Assert(reset.Settings.EqIncludes.Count == 0 && reset.Settings.Rules.Count == 0,
        "settings reset retained Room EQ links or rules");
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertThrows<T>(Action action, string message) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }
    throw new InvalidOperationException(message);
}
