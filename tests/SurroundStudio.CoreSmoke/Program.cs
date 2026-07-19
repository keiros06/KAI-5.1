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
    TestPresetConfigs();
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
    Assert(migrated.Settings.SchemaVersion == 5 && migrated.Settings.ChannelLayout == "auto",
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
void TestPresetConfigs()
{
    foreach (var presetName in PresetCatalog.Names)
    {
        var settings = PresetCatalog.Apply(new StudioSettings
        {
            Enabled = true,
            AutoSwitch = false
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
            Assert(text.Contains("+-"), presetName + ": rear subtraction is not valid Copy grammar");
            Assert(!Regex.IsMatch(text, @"\*[A-Z0-9]+-\d", RegexOptions.IgnoreCase),
                presetName + ": unsafe subtraction found");
        }
        else
        {
            Assert(!text.Contains("outputChannelCount >= 6"), presetName + ": passthrough preset rematrixes channels");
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
    Assert(applied < -7, "unsafe positive master/trim was not limited");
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
    Assert(custom.SchemaVersion == 5 && custom.CustomGraphicEqPresets["My preset"]["31"] == GraphicEqualizer.MaximumGainDb,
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
    Assert(double.Parse(preamp.Groups[1].Value, CultureInfo.InvariantCulture) <= -18.5,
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
