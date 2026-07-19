using System.Text;

namespace SurroundStudio.Core;

public enum AppLogLevel
{
    Info,
    Warning,
    Error
}

public sealed record AppLogEntry(
    DateTime TimestampUtc,
    AppLogLevel Level,
    string Source,
    string Message,
    string Details);

public static class AppLog
{
    private const long MaximumBytes = 2 * 1024 * 1024;
    private static readonly object Sync = new();

    public static string Path => System.IO.Path.Combine(AppPaths.LocalRoot, "kai-5.1.log");

    public static event Action<AppLogEntry>? EntryWritten;

    public static void Info(string source, string message, string details = "") =>
        Write(AppLogLevel.Info, source, message, details);

    public static void Warning(string source, string message, string details = "") =>
        Write(AppLogLevel.Warning, source, message, details);

    public static void Error(string source, string message, Exception? error = null) =>
        Write(AppLogLevel.Error, source, message, error?.ToString() ?? string.Empty);

    public static void Write(
        AppLogLevel level,
        string source,
        string message,
        string details = "")
    {
        var entry = new AppLogEntry(
            DateTime.UtcNow,
            level,
            SingleLine(source, 80),
            SingleLine(message, 600),
            SingleLine(details, 3000));
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(AppPaths.LocalRoot);
                RotateIfNeeded();
                var line =
                    $"{entry.TimestampUtc:O} [{entry.Level.ToString().ToUpperInvariant()}] " +
                    $"{entry.Source}: {entry.Message}" +
                    (entry.Details.Length > 0 ? $" | {entry.Details}" : string.Empty) +
                    Environment.NewLine;
                File.AppendAllText(Path, line, new UTF8Encoding(false));
            }
        }
        catch
        {
            // Logging must never break audio control or Native Messaging.
        }

        try
        {
            EntryWritten?.Invoke(entry);
        }
        catch
        {
            // A UI subscriber must not break the caller.
        }
    }

    public static string ReadTail(int maximumLines = 500)
    {
        try
        {
            lock (Sync)
            {
                if (!File.Exists(Path))
                {
                    return "Журнал пока пуст.";
                }
                return string.Join(
                    Environment.NewLine,
                    File.ReadLines(Path, Encoding.UTF8).TakeLast(Math.Clamp(maximumLines, 20, 2000)));
            }
        }
        catch (Exception error)
        {
            return "Не удалось прочитать журнал: " + error.Message;
        }
    }

    public static void Clear()
    {
        lock (Sync)
        {
            Directory.CreateDirectory(AppPaths.LocalRoot);
            File.WriteAllText(Path, string.Empty, new UTF8Encoding(false));
        }
        Info("Journal", "Журнал очищен пользователем.");
    }

    private static void RotateIfNeeded()
    {
        if (!File.Exists(Path) || new FileInfo(Path).Length < MaximumBytes)
        {
            return;
        }
        var previous = Path + ".1";
        if (File.Exists(previous))
        {
            File.Delete(previous);
        }
        File.Move(Path, previous);
    }

    private static string SingleLine(string? value, int maximumLength)
    {
        var text = (value ?? string.Empty)
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Replace('\0', ' ')
            .Trim();
        return text.Length <= maximumLength ? text : text[..maximumLength];
    }
}
