using Microsoft.Win32;

namespace SurroundStudio.Core;

public static class AppPaths
{
    public const string NativeHostName = "com.andrew.surround_studio";
    public const string NativeHostRegistryPath = @"Software\Google\Chrome\NativeMessagingHosts\com.andrew.surround_studio";
    public const string StudioIncludeLine = @"Include: SurroundStudio\active.txt";

    public static string LocalRoot => Environment.GetEnvironmentVariable("SURROUND_STUDIO_LOCAL_ROOT") is { Length: > 0 } overridePath
        ? overridePath
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SurroundStudio");

    public static string StatePath => Path.Combine(LocalRoot, "state.json");
    public static string LogPath => Path.Combine(LocalRoot, "host.log");

    public static string? GetApoInstallPath() => Environment.GetEnvironmentVariable("SURROUND_STUDIO_APO_INSTALL_PATH") is { Length: > 0 } overridePath
        ? overridePath
        : ReadEqualizerApoValue("InstallPath");

    public static string? GetApoConfigPath() => Environment.GetEnvironmentVariable("SURROUND_STUDIO_APO_CONFIG_PATH") is { Length: > 0 } overridePath
        ? overridePath
        : ReadEqualizerApoValue("ConfigPath");

    public static string? GetStudioConfigDirectory()
    {
        var configPath = GetApoConfigPath();
        return string.IsNullOrWhiteSpace(configPath) ? null : Path.Combine(configPath, "SurroundStudio");
    }

    public static string? GetActiveConfigPath()
    {
        var directory = GetStudioConfigDirectory();
        return directory is null ? null : Path.Combine(directory, "active.txt");
    }

    public static string? GetEqDirectory()
    {
        var directory = GetStudioConfigDirectory();
        return directory is null ? null : Path.Combine(directory, "eq");
    }

    private static string? ReadEqualizerApoValue(string name)
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\EqualizerAPO");
            if (key?.GetValue(name) is string value && !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }
}
