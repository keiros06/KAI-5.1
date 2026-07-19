using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SurroundStudio.Core;

public static class ApoConfigGenerator
{
    private const double SpeedOfSoundMetersPerSecond = 343.0;
    private const double SafetyMarginDb = 0.5;
    private const double ImportedEqReserveDb = 6.0;

    public static ApoBuildResult Build(StudioState state)
    {
        var settings = SettingsSanitizer.Sanitize(state.Settings);
        var effectiveActive = IsEffectiveActive(state, settings);
        var builder = new StringBuilder();
        builder.AppendLine("# KAI 5.1 - generated file. Do not edit while the controller is running.");
        builder.AppendLine($"# Generated UTC: {DateTime.UtcNow:O}");
        builder.AppendLine("Device: all");
        builder.AppendLine("Channel: ALL");

        if (!effectiveActive)
        {
            builder.AppendLine("Stage: post-mix");
            builder.AppendLine("# BYPASS: processing is disabled or no allowed streaming track is playing.");
            return new ApoBuildResult(builder.ToString(), false, "bypass");
        }

        var profile = PresetCatalog.Resolve(settings, state.Playback, out var effectivePreset);
        var resolvedLayout = DiagnosticsService.ResolveChannelLayout(settings.ChannelLayout);
        var rearLeft = resolvedLayout == "side" ? "SL" : "RL";
        var rearRight = resolvedLayout == "side" ? "SR" : "RR";
        var requestedPreampDb = profile.HeadroomDb + settings.MasterGainDb;
        var estimatedMatrixPeakDb = EstimateMatrixPeakDb(profile);
        var maximumTrimDb = settings.CalibrationEnabled
            ? settings.Channels.Values.Max(channel => channel.TrimDb)
            : 0;
        var eqReserveDb = settings.EqIncludes.Count > 0 ? ImportedEqReserveDb : 0;
        var graphicEqReserveDb = settings.GraphicEqEnabled
            ? Math.Max(0, settings.GraphicEqGainsDb.Values.Max())
            : 0;
        var safePreampDb = -(estimatedMatrixPeakDb + Math.Max(0, maximumTrimDb) + eqReserveDb + graphicEqReserveDb + SafetyMarginDb);
        var appliedPreampDb = Math.Min(requestedPreampDb, safePreampDb);

        builder.AppendLine($"# Preset: {effectivePreset}");
        builder.AppendLine($"# Output layout: {resolvedLayout} (requested: {settings.ChannelLayout})");
        builder.AppendLine($"# Source domain: {SafeComment(state.Playback.Domain)}");
        builder.AppendLine($"# Requested preamp: {Number(requestedPreampDb)} dB");
        builder.AppendLine($"# Safety-limited preamp: {Number(appliedPreampDb)} dB");

        if (profile.UpmixEnabled)
        {
            AppendStereoUpmix(builder, settings, profile, rearLeft, rearRight);
        }

        // Room correction belongs to post-mix so it runs exactly once for the
        // final 5.1 endpoint. Native multichannel sources are never rematrixed.
        builder.AppendLine("Stage: post-mix");
        builder.AppendLine("Channel: ALL");
        builder.AppendLine($"Preamp: {Number(appliedPreampDb)} dB");
        AppendGraphicEqualizer(builder, settings);
        AppendCalibration(builder, settings, rearLeft, rearRight);
        builder.AppendLine("Channel: ALL");
        builder.AppendLine("Stage: post-mix");
        return new ApoBuildResult(builder.ToString(), true, effectivePreset);
    }

    public static void WriteAtomic(string path, string text)
    {
        var directory = Path.GetDirectoryName(path) ?? throw new InvalidOperationException("Некорректный путь APO-конфига.");
        Directory.CreateDirectory(directory);
        var normalizedPath = Path.GetFullPath(path).ToUpperInvariant();
        var mutexId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedPath)))[..24];
        using var mutex = new Mutex(false, @"Local\KAI51_APO_" + mutexId);
        var lockTaken = false;
        try
        {
            try
            {
                lockTaken = mutex.WaitOne(TimeSpan.FromSeconds(15));
            }
            catch (AbandonedMutexException)
            {
                lockTaken = true;
            }
            if (!lockTaken)
            {
                throw new IOException("Не удалось получить межпроцессную блокировку APO-конфига.");
            }
            WriteAtomicLocked(path, text, directory);
        }
        finally
        {
            if (lockTaken) mutex.ReleaseMutex();
        }
    }

    private static void WriteAtomicLocked(string path, string text, string directory)
    {
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, text, new UTF8Encoding(false));
            const int maximumAttempts = 12;
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    File.Move(temporaryPath, path, true);
                    break;
                }
                catch (Exception error) when (
                    (error is IOException or UnauthorizedAccessException) &&
                    attempt < maximumAttempts)
                {
                    // Equalizer APO briefly opens the active file while
                    // reloading it. Retrying avoids exposing a transient
                    // sharing violation as a failed Apply operation.
                    Thread.Sleep(40 * attempt);
                }
            }
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static void AppendStereoUpmix(
        StringBuilder builder,
        StudioSettings settings,
        MixProfile profile,
        string rearLeft,
        string rearRight)
    {
        var front = DbToLinear(profile.FrontLevelDb);
        var center = DbToLinear(profile.CenterLevelDb) * 0.5;
        var lfe = DbToLinear(profile.LfeLevelDb) * 0.5;
        var surround = DbToLinear(profile.SurroundLevelDb);
        var surroundCross = surround * profile.SurroundSeparation;

        builder.AppendLine("Stage: pre-mix");
        builder.AppendLine("Channel: ALL");
        // Chromium commonly opens a six-channel shared-mode stream on a 5.1
        // endpoint even for stereo web content, leaving C/LFE/RL/RR silent.
        // KAI's browser-controlled upmix must therefore accept both the real
        // two-channel stream and that six-channel container. Native 5.1 is
        // preserved by selecting the dedicated Native 5.1 profile.
        builder.AppendLine("If: outputChannelCount >= 6 and (inputChannelCount == 2 or inputChannelCount == 6)");
        builder.AppendLine("Copy: " + string.Join(' ', new[]
        {
            // All assignments in one Copy command are atomic: every source
            // refers to the original stereo frame. This follows the official
            // E-APO upmix example and avoids relying on virtual channels.
            $"L={Number(front)}*L",
            $"R={Number(front)}*R",
            $"C={Number(center)}*L+{Number(center)}*R",
            $"LFE={Number(lfe)}*L+{Number(lfe)}*R",
            // Equalizer APO separates Copy terms with '+'. A negative
            // coefficient must be written as "+-x*channel".
            $"{rearLeft}={Number(surround)}*L+-{Number(surroundCross)}*R",
            $"{rearRight}={Number(surround)}*R+-{Number(surroundCross)}*L"
        }));

        if (settings.BassManagementEnabled)
        {
            AppendLinkwitzRileyHighPass(builder, "L R", settings.FrontCrossoverHz);
            AppendLinkwitzRileyHighPass(builder, "C", settings.CenterCrossoverHz);
            AppendLinkwitzRileyHighPass(builder, $"{rearLeft} {rearRight}", settings.SurroundCrossoverHz);
        }

        AppendBandLimit(builder, "C", profile.CenterHighPassHz, profile.CenterLowPassHz);
        AppendBandLimit(builder, $"{rearLeft} {rearRight}", profile.SurroundHighPassHz, profile.SurroundLowPassHz);
        builder.AppendLine("Channel: LFE");
        builder.AppendLine($"Filter: ON LP Fc {Number(settings.LfeLowPassHz)} Hz");

        if (profile.SurroundDelayMs >= 0.01)
        {
            builder.AppendLine($"Channel: {rearLeft} {rearRight}");
            builder.AppendLine($"Delay: {Number(profile.SurroundDelayMs)} ms");
        }

        builder.AppendLine("Channel: ALL");
        builder.AppendLine("EndIf:");
    }

    private static bool IsEffectiveActive(StudioState state, StudioSettings settings)
    {
        if (!settings.Enabled)
        {
            return false;
        }

        if (!settings.AutoSwitch)
        {
            return true;
        }

        var playbackIsFresh = DateTime.UtcNow - state.Playback.UpdatedUtc < TimeSpan.FromSeconds(20);
        return state.ExtensionConnected &&
               state.Playback.Playing &&
               playbackIsFresh &&
               IsAllowedDomain(state.Playback.Domain, settings.AllowedDomains);
    }

    private static bool IsAllowedDomain(string domain, IEnumerable<string> allowedDomains)
    {
        var host = (domain ?? string.Empty).Trim().ToLowerInvariant();
        return host.Length > 0 && allowedDomains.Any(allowed =>
            host.Equals(allowed, StringComparison.OrdinalIgnoreCase) ||
            host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase));
    }

    private static void AppendCalibration(
        StringBuilder builder,
        StudioSettings settings,
        string rearLeft,
        string rearRight)
    {
        var mappings = new[]
        {
            (Key: "FL", Apo: "L"),
            (Key: "FR", Apo: "R"),
            (Key: "C", Apo: "C"),
            (Key: "SUB", Apo: "LFE"),
            (Key: "RL", Apo: rearLeft),
            (Key: "RR", Apo: rearRight)
        };

        var physicalChannels = mappings.Select(mapping => settings.Channels[mapping.Key]).ToArray();
        var maxDistance = physicalChannels.Max(channel => channel.DistanceMeters);
        foreach (var mapping in mappings)
        {
            var channel = settings.Channels[mapping.Key];
            builder.AppendLine($"Channel: {mapping.Apo}");

            if (settings.CalibrationEnabled)
            {
                builder.AppendLine($"Preamp: {Number(channel.TrimDb)} dB");
                var delayMs = Math.Max(0, maxDistance - channel.DistanceMeters) / SpeedOfSoundMetersPerSecond * 1000.0;
                if (delayMs >= 0.01)
                {
                    builder.AppendLine($"Delay: {Number(delayMs)} ms");
                }
            }

            if (settings.EqIncludes.TryGetValue(mapping.Key, out var include))
            {
                builder.AppendLine("Include: " + include.Replace('/', '\\'));
            }
        }
    }

    private static void AppendGraphicEqualizer(StringBuilder builder, StudioSettings settings)
    {
        if (!settings.GraphicEqEnabled)
        {
            return;
        }

        builder.AppendLine("# Built-in graphic EQ (global, independent from per-channel Room EQ includes)");
        builder.AppendLine("Channel: ALL");
        builder.AppendLine("GraphicEQ: " + string.Join("; ", GraphicEqualizer.Bands.Select(band =>
            $"{band.FrequencyHz} {Number(settings.GraphicEqGainsDb[band.Key])}")));
    }

    private static double EstimateMatrixPeakDb(MixProfile profile)
    {
        if (!profile.UpmixEnabled)
        {
            return Math.Max(0, profile.FrontLevelDb);
        }

        var front = DbToLinear(profile.FrontLevelDb);
        var center = DbToLinear(profile.CenterLevelDb);
        var lfe = DbToLinear(profile.LfeLevelDb);
        var surround = DbToLinear(profile.SurroundLevelDb) * (1 + profile.SurroundSeparation);
        var peak = Math.Max(Math.Max(front, center), Math.Max(lfe, surround));
        return Math.Max(0, 20.0 * Math.Log10(Math.Max(peak, 0.000001)));
    }

    private static void AppendBandLimit(StringBuilder builder, string channels, double highPassHz, double lowPassHz)
    {
        builder.AppendLine($"Channel: {channels}");
        builder.AppendLine($"Filter: ON HP Fc {Number(highPassHz)} Hz");
        builder.AppendLine($"Filter: ON LP Fc {Number(lowPassHz)} Hz");
    }

    private static void AppendLinkwitzRileyHighPass(StringBuilder builder, string channels, double frequencyHz)
    {
        builder.AppendLine($"Channel: {channels}");
        builder.AppendLine($"Filter: ON HP Fc {Number(frequencyHz)} Hz");
        builder.AppendLine($"Filter: ON HP Fc {Number(frequencyHz)} Hz");
    }

    private static void AppendLinkwitzRileyLowPass(StringBuilder builder, string channels, double frequencyHz)
    {
        builder.AppendLine($"Channel: {channels}");
        builder.AppendLine($"Filter: ON LP Fc {Number(frequencyHz)} Hz");
        builder.AppendLine($"Filter: ON LP Fc {Number(frequencyHz)} Hz");
    }

    private static double DbToLinear(double db) => Math.Pow(10.0, db / 20.0);

    private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string SafeComment(string value) => (value ?? string.Empty)
        .Replace('\r', ' ')
        .Replace('\n', ' ')
        .Trim();
}
