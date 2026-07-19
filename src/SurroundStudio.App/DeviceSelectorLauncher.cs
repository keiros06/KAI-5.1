using System.ComponentModel;
using System.Diagnostics;
using SurroundStudio.Core;

namespace SurroundStudio.App;

internal sealed record DeviceSelectorLaunchPlan(
    string ExecutablePath,
    string WorkingDirectory,
    string? QtPlatformDirectory)
{
    public ProcessStartInfo CreateStartInfo() => new()
    {
        FileName = ExecutablePath,
        WorkingDirectory = WorkingDirectory,
        UseShellExecute = true,
        Verb = "runas"
    };

    public string LogDetails =>
        $"Executable={ExecutablePath}; WorkingDirectory={WorkingDirectory}; " +
        $"QtPlatforms={QtPlatformDirectory ?? "not found"}";
}

internal static class DeviceSelectorLauncher
{
    private const int OperationCancelled = 1223;

    private static readonly string[] ExecutableNames =
    {
        "DeviceSelector.exe", // Equalizer APO 1.4+
        "Configurator.exe"    // Older Equalizer APO releases
    };

    private static readonly string[] QtPlatformRelativeDirectories =
    {
        @"qt\platforms",         // Equalizer APO 1.4.x
        "platforms",
        @"qt\plugins\platforms",
        @"plugins\platforms"
    };

    public static bool Launch(IWin32Window? owner)
    {
        try
        {
            var plan = CreatePlan(AppPaths.GetApoInstallPath());
            AppLog.Info(
                "Device Selector",
                "Запуск средства выбора устройств Equalizer APO.",
                plan.LogDetails);

            if (Process.Start(plan.CreateStartInfo()) is null)
            {
                throw new InvalidOperationException("Process.Start returned null.");
            }

            return true;
        }
        catch (Win32Exception error) when (error.NativeErrorCode == OperationCancelled)
        {
            AppLog.Warning(
                "Device Selector",
                "Запуск отменён пользователем.",
                $"NativeErrorCode={error.NativeErrorCode}");
            MessageBox.Show(
                owner,
                Localized(
                    "Запуск Device Selector отменён.",
                    "Device Selector launch was cancelled.",
                    "Der Start des Device Selectors wurde abgebrochen.",
                    "Le lancement de Device Selector a été annulé."),
                "KAI 5.1",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return false;
        }
        catch (Exception error)
        {
            AppLog.Error(
                "Device Selector",
                "Не удалось запустить средство выбора устройств Equalizer APO.",
                error);
            MessageBox.Show(
                owner,
                Localized(
                    "Не удалось открыть Device Selector Equalizer APO. Проверь установку Equalizer APO и журнал KAI 5.1.\n\n",
                    "Could not open Equalizer APO Device Selector. Check the Equalizer APO installation and the KAI 5.1 log.\n\n",
                    "Der Equalizer APO Device Selector konnte nicht geöffnet werden. Prüfe die Equalizer-APO-Installation und das KAI-5.1-Protokoll.\n\n",
                    "Impossible d’ouvrir Device Selector d’Equalizer APO. Vérifiez l’installation d’Equalizer APO et le journal KAI 5.1.\n\n") +
                error.Message,
                "KAI 5.1",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }
    }

    internal static DeviceSelectorLaunchPlan CreatePlan(string? installPath)
    {
        if (string.IsNullOrWhiteSpace(installPath))
        {
            throw new DirectoryNotFoundException(Localized(
                "Каталог установки Equalizer APO не найден.",
                "The Equalizer APO installation folder was not found.",
                "Der Installationsordner von Equalizer APO wurde nicht gefunden.",
                "Le dossier d’installation d’Equalizer APO est introuvable."));
        }

        var root = Path.GetFullPath(installPath.Trim());
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(Localized(
                "Каталог установки Equalizer APO не найден: ",
                "The Equalizer APO installation folder was not found: ",
                "Der Installationsordner von Equalizer APO wurde nicht gefunden: ",
                "Le dossier d’installation d’Equalizer APO est introuvable : ") + root);
        }

        var executable = ExecutableNames
            .Select(name => Path.Combine(root, name))
            .FirstOrDefault(File.Exists);
        if (executable is null)
        {
            throw new FileNotFoundException(Localized(
                "В каталоге Equalizer APO не найден DeviceSelector.exe или Configurator.exe: ",
                "DeviceSelector.exe or Configurator.exe was not found in the Equalizer APO folder: ",
                "DeviceSelector.exe oder Configurator.exe wurde im Equalizer-APO-Ordner nicht gefunden: ",
                "DeviceSelector.exe ou Configurator.exe est introuvable dans le dossier Equalizer APO : ") + root);
        }

        var qtPlatformDirectory = QtPlatformRelativeDirectories
            .Select(relative => Path.Combine(root, relative))
            .FirstOrDefault(directory => File.Exists(Path.Combine(directory, "qwindows.dll")));
        if (qtPlatformDirectory is null)
        {
            throw new FileNotFoundException(Localized(
                "Не найден Qt-плагин qwindows.dll для Device Selector. Восстанови установку Equalizer APO: ",
                "The qwindows.dll Qt plug-in required by Device Selector was not found. Repair the Equalizer APO installation: ",
                "Das für den Device Selector erforderliche Qt-Plug-in qwindows.dll wurde nicht gefunden. Repariere die Equalizer-APO-Installation: ",
                "Le plug-in Qt qwindows.dll requis par Device Selector est introuvable. Réparez l’installation d’Equalizer APO : ") + root);
        }

        return new DeviceSelectorLaunchPlan(executable, root, qtPlatformDirectory);
    }

    private static string Localized(string russian, string english, string german, string french) =>
        LanguagePreference.Current switch
        {
            "ru" => russian,
            "de" => german,
            "fr" => french,
            _ => english
        };
}
