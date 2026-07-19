using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SurroundStudio.Core;

public sealed class StudioController
{
    private const long MaximumEqualizerBytes = 1024 * 1024;
    private static readonly string[] ChannelKeys = { "FL", "FR", "C", "SUB", "RL", "RR" };
    private static readonly HashSet<string> ChannelKeySet = new(ChannelKeys, StringComparer.OrdinalIgnoreCase);
    private static readonly Regex FilterLine = new(
        @"^Filter(?:\s+\d+)?\s*:\s*(?:ON|OFF)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex GainValue = new(
        @"\bGain\s+([+-]?\d+(?:[\.,]\d+)?)\s*dB\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex PreampLine = new(
        @"^Preamp\s*:\s*([+-]?\d+(?:[\.,]\d+)?)\s*dB\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly StateStore _store = new();

    public StudioState GetState() => _store.Read();

    public DiagnosticReport GetDiagnostics() => DiagnosticsService.GetReport();

    public StudioState ResetRuntime() => Apply(_store.Update(state =>
    {
        state.ExtensionConnected = false;
        state.Playback = new PlaybackMetadata();
        return state;
    }));

    public StudioState ResetSettings()
    {
        var result = Apply(_store.Update(state =>
        {
            var wasEnabled = state.Settings.Enabled;
            var autoSwitch = state.Settings.AutoSwitch;
            state.Settings = new StudioSettings
            {
                Enabled = wasEnabled,
                AutoSwitch = autoSwitch
            };
            return state;
        }));
        AppLog.Info(
            "Settings",
            "Восстановлены исходные настройки.",
            "Profiles, levels, calibration, graphic EQ, Room EQ links and rules were reset; DSP power state was preserved.");
        return result;
    }

    public StudioState SaveSettings(StudioSettings settings)
    {
        var result = Apply(_store.Update(state =>
        {
            state.Settings = SettingsSanitizer.Sanitize(settings);
            return state;
        }));
        var resolvedLayout = DiagnosticsService.ResolveChannelLayout(result.Settings.ChannelLayout);
        AppLog.Info(
            "Settings",
            "Настройки применены.",
            $"Preset={result.Settings.PresetName}; Active={result.EffectiveActive}; " +
            $"Layout={result.Settings.ChannelLayout}->{resolvedLayout}");
        return result;
    }

    public StudioState SetEnabled(bool enabled)
    {
        var result = Apply(_store.Update(state =>
        {
            state.Settings.Enabled = enabled;
            return state;
        }));
        AppLog.Info("DSP", enabled ? "Обработка включена." : "Обработка выключена.");
        return result;
    }

    public StudioState ApplyPreset(string presetName)
    {
        var result = Apply(_store.Update(state =>
        {
            state.Settings = PresetCatalog.Apply(state.Settings, presetName);
            return state;
        }));
        AppLog.Info("Preset", "Профиль применён.", result.Settings.PresetName);
        return result;
    }

    public StudioState SetExtensionConnected(bool connected) => Apply(_store.Update(state =>
    {
        state.ExtensionConnected = connected;
        if (!connected)
        {
            state.Playback.Playing = false;
            state.Playback.UpdatedUtc = DateTime.UtcNow;
        }
        return state;
    }));

    public StudioState UpdatePlayback(PlaybackMetadata playback) => Apply(_store.Update(state =>
    {
        state.Playback = SanitizePlayback(playback);
        state.ExtensionConnected = true;
        return state;
    }));

    public StudioState ImportEqualizer(string channelKey, string sourcePath)
    {
        var key = (channelKey ?? string.Empty).ToUpperInvariant();
        try
        {
            if (!ChannelKeySet.Contains(key))
            {
                throw new ArgumentException("Неизвестный канал.", nameof(channelKey));
            }
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException("Файл фильтров не найден.", sourcePath);
            }
            var info = new FileInfo(sourcePath);
            if (info.Length <= 0 || info.Length > MaximumEqualizerBytes)
            {
                throw new InvalidDataException("Файл REW пуст или превышает безопасный размер 1 МБ.");
            }

            var sanitizedText = ValidateEqualizerText(File.ReadAllText(sourcePath, Encoding.UTF8));
            var eqDirectory = AppPaths.GetEqDirectory()
                ?? throw new InvalidOperationException("Equalizer APO не найден.");
            Directory.CreateDirectory(eqDirectory);
            var targetName = key + ".txt";
            ApoConfigGenerator.WriteAtomic(Path.Combine(eqDirectory, targetName), sanitizedText);
            var result = Apply(_store.Update(state =>
            {
                state.Settings.EqIncludes[key] = @"eq\" + targetName;
                return state;
            }));
            AppLog.Info("REW", "Фильтры импортированы.", $"Channel={key}; File={sourcePath}");
            return result;
        }
        catch (Exception error)
        {
            AppLog.Error("REW", $"Импорт для канала {key} отклонён: {error.Message}", error);
            throw;
        }
    }

    public StudioState RemoveEqualizer(string channelKey)
    {
        var key = (channelKey ?? string.Empty).ToUpperInvariant();
        try
        {
            if (!ChannelKeySet.Contains(key))
            {
                throw new ArgumentException("Неизвестный канал.", nameof(channelKey));
            }
            var eqDirectory = AppPaths.GetEqDirectory();
            var path = eqDirectory is null ? null : Path.Combine(eqDirectory, key + ".txt");
            if (path is not null && File.Exists(path))
            {
                File.Delete(path);
            }
            var result = Apply(_store.Update(state =>
            {
                state.Settings.EqIncludes.Remove(key);
                return state;
            }));
            AppLog.Info("REW", "Фильтры удалены.", "Channel=" + key);
            return result;
        }
        catch (Exception error)
        {
            AppLog.Error("REW", $"Не удалось удалить фильтры {key}: {error.Message}", error);
            throw;
        }
    }

    public StudioState RebuildConfig() => Apply(_store.Read());

    private StudioState Apply(StudioState state)
    {
        var previousError = state.LastError;
        state.Settings = SettingsSanitizer.Sanitize(state.Settings);
        state.Settings.EqIncludes = CanonicalizeEqualizerIncludes(state.Settings.EqIncludes);
        var build = ApoConfigGenerator.Build(state);
        try
        {
            var activePath = AppPaths.GetActiveConfigPath();
            if (activePath is null)
            {
                throw new InvalidOperationException("Equalizer APO не найден в реестре Windows.");
            }
            ApoConfigGenerator.WriteAtomic(activePath, build.Text);
        }
        catch (Exception error)
        {
            state.EffectiveActive = false;
            state.EffectivePreset = "error";
            state.LastError = "Конфигурация APO не применена: " + error.Message;
            _store.Write(state);
            AppLog.Error("Equalizer APO", state.LastError, error);
            throw new InvalidOperationException(state.LastError, error);
        }

        state.EffectiveActive = build.EffectiveActive;
        state.EffectivePreset = build.EffectivePreset;
        state.LastError = string.Empty;
        var result = _store.Write(state);
        if (!string.IsNullOrWhiteSpace(previousError))
        {
            AppLog.Info("Equalizer APO", "Запись конфигурации восстановлена.", $"Path={AppPaths.GetActiveConfigPath()}");
        }
        return result;
    }

    private static Dictionary<string, string> CanonicalizeEqualizerIncludes(
        IReadOnlyDictionary<string, string>? includes)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (includes is null)
        {
            return result;
        }
        foreach (var key in ChannelKeys)
        {
            if (includes.ContainsKey(key))
            {
                result[key] = @"eq\" + key + ".txt";
            }
        }
        return result;
    }

    private static PlaybackMetadata SanitizePlayback(PlaybackMetadata? playback)
    {
        playback ??= new PlaybackMetadata();
        return new PlaybackMetadata
        {
            Domain = Limit(playback.Domain, 200).ToLowerInvariant(),
            Url = string.Empty,
            Title = Limit(playback.Title, 300),
            Artist = Limit(playback.Artist, 300),
            Album = Limit(playback.Album, 300),
            Playing = playback.Playing,
            UpdatedUtc = DateTime.UtcNow
        };
    }

    private static string ValidateEqualizerText(string text)
    {
        var output = new List<string>();
        var filterCount = 0;
        var lineNumber = 0;
        using var reader = new StringReader(text.Replace("\0", string.Empty));
        while (reader.ReadLine() is { } rawLine)
        {
            lineNumber++;
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                output.Add(line);
                continue;
            }

            var preamp = PreampLine.Match(line);
            if (preamp.Success)
            {
                var value = ParseNumber(preamp.Groups[1].Value, lineNumber);
                if (value > 0 || value < -30)
                {
                    throw new InvalidDataException(
                        $"Строка {lineNumber}: REW Preamp должен быть от -30 до 0 дБ.");
                }
                output.Add($"Preamp: {value.ToString("0.####", CultureInfo.InvariantCulture)} dB");
                continue;
            }

            if (!FilterLine.IsMatch(line))
            {
                throw new InvalidDataException(
                    $"Строка {lineNumber}: разрешены только комментарии, Preamp и Filter из экспорта REW.");
            }
            foreach (Match gain in GainValue.Matches(line))
            {
                if (ParseNumber(gain.Groups[1].Value, lineNumber) > 6)
                {
                    throw new InvalidDataException(
                        $"Строка {lineNumber}: усиление фильтра выше +6 дБ небезопасно.");
                }
            }
            filterCount++;
            output.Add(line);
        }

        if (filterCount == 0)
        {
            throw new InvalidDataException("В файле не найдено ни одного фильтра REW.");
        }
        return string.Join(Environment.NewLine, output) + Environment.NewLine;
    }

    private static double ParseNumber(string value, int lineNumber)
    {
        if (!double.TryParse(
                value.Replace(',', '.'),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed) ||
            double.IsNaN(parsed) ||
            double.IsInfinity(parsed))
        {
            throw new InvalidDataException($"Строка {lineNumber}: некорректное числовое значение.");
        }
        return parsed;
    }

    private static string Limit(string? value, int length)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= length ? text : text[..length];
    }
}
