using System.Text;
using System.Text.Json;

namespace SurroundStudio.Core;

public sealed class StateStore
{
    private const long MaximumStateBytes = 2 * 1024 * 1024;
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private const string MutexName = @"Local\SurroundStudio.State.v1";

    public StudioState Read() => WithLock(() =>
    {
        var state = ReadUnlocked(out var legacyUrlRemoved);
        if (legacyUrlRemoved)
        {
            // Purge full URLs persisted by pre-1.1 builds as soon as the state is read.
            WriteUnlocked(state);
        }
        return state;
    });

    public StudioState Update(Func<StudioState, StudioState> update) => WithLock(() =>
    {
        var state = ReadUnlocked(out _);
        state = update(state) ?? state;
        state = SanitizeState(state);
        state.UpdatedUtc = DateTime.UtcNow;
        WriteUnlocked(state);
        return state;
    });

    public StudioState Write(StudioState state) => WithLock(() =>
    {
        state = SanitizeState(state);
        state.UpdatedUtc = DateTime.UtcNow;
        WriteUnlocked(state);
        return state;
    });

    private static StudioState ReadUnlocked(out bool legacyUrlRemoved)
    {
        legacyUrlRemoved = false;
        if (!File.Exists(AppPaths.StatePath))
        {
            return new StudioState();
        }

        try
        {
            if (new FileInfo(AppPaths.StatePath).Length > MaximumStateBytes)
            {
                throw new InvalidDataException("Файл состояния KAI 5.1 превышает безопасный размер.");
            }
            var json = File.ReadAllText(AppPaths.StatePath, Encoding.UTF8);
            var state = JsonSerializer.Deserialize<StudioState>(json, JsonOptions) ?? new StudioState();
            legacyUrlRemoved = !string.IsNullOrEmpty(state.Playback?.Url);
            return SanitizeState(state);
        }
        catch
        {
            return new StudioState();
        }
    }

    private static void WriteUnlocked(StudioState state)
    {
        state = SanitizeState(state);
        Directory.CreateDirectory(AppPaths.LocalRoot);
        var json = JsonSerializer.Serialize(state, JsonOptions);
        var temporaryPath = AppPaths.StatePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
        File.Move(temporaryPath, AppPaths.StatePath, true);
    }

    private static StudioState SanitizeState(StudioState? state)
    {
        state ??= new StudioState();
        state.Settings = SettingsSanitizer.Sanitize(state.Settings);
        state.Playback = SanitizePlayback(state.Playback);
        return state;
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
            UpdatedUtc = playback.UpdatedUtc
        };
    }

    private static string Limit(string? value, int maximumLength)
    {
        var text = (value ?? string.Empty).Trim();
        return text.Length <= maximumLength ? text : text[..maximumLength];
    }

    private static T WithLock<T>(Func<T> action)
    {
        using var mutex = new Mutex(false, MutexName);
        var acquired = false;
        try
        {
            try
            {
                acquired = mutex.WaitOne(TimeSpan.FromSeconds(10));
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
            {
                throw new TimeoutException("Не удалось получить блокировку состояния KAI 5.1.");
            }

            return action();
        }
        finally
        {
            if (acquired)
            {
                mutex.ReleaseMutex();
            }
        }
    }
}
