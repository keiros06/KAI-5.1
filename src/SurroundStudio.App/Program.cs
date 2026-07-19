using SurroundStudio.Core;

namespace SurroundStudio.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, eventArgs) =>
            AppLog.Error("Desktop", "Необработанная ошибка интерфейса.", eventArgs.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
            AppLog.Error(
                "Desktop",
                "Критическая ошибка процесса.",
                eventArgs.ExceptionObject as Exception);

        AppLog.Info(
            "Desktop",
            "KAI 5.1 запущен.",
            $"Version={Application.ProductVersion}; Theme={ThemePreference.Current}; DPI=PerMonitorV2");
        try
        {
            var diagnostics = DiagnosticsService.GetReport();
            var endpoint = diagnostics.Endpoints.FirstOrDefault(item => item.IsDefault);
            var requestedLayout = new StateStore().Read().Settings.ChannelLayout;
            var resolvedLayout = DiagnosticsService.ResolveChannelLayout(requestedLayout);
            AppLog.Info(
                "Audio",
                endpoint is null
                    ? "Аудиовыход Windows по умолчанию не определён."
                    : "Аудиовыход Windows определён.",
                endpoint is null
                    ? $"APO={diagnostics.ApoInstalled}; MeterError={diagnostics.MeterError}"
                    : $"Name={endpoint.Name}; Channels={endpoint.Channels}; " +
                      $"Mask=0x{endpoint.ChannelMask:X}; APOAttached={endpoint.EqualizerApoAttached}; " +
                      $"PreMix={endpoint.PreMixApoAttached}; PostMix={endpoint.PostMixApoAttached}; " +
                      $"Layout={requestedLayout}->{resolvedLayout}; MeterChannels={diagnostics.MeterChannelCount}");
        }
        catch (Exception error)
        {
            AppLog.Warning("Audio", "Стартовая диагностика аудиовыхода не выполнена.", error.Message);
        }
        var form = new StudioForm();
        LogUi.Attach(form);
        Application.Run(form);
        AppLog.Info("Desktop", "KAI 5.1 закрыт.");
    }
}
