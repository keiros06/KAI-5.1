using SurroundStudio.Core;

namespace SurroundStudio.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var startHidden = args.Any(argument =>
            argument.Equals("--background", StringComparison.OrdinalIgnoreCase));
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\KAI51.Desktop.Show");
        using var instanceMutex = new Mutex(true, @"Local\KAI51.Desktop.Instance", out var firstInstance);
        if (!firstInstance)
        {
            if (!startHidden)
            {
                showSignal.Set();
            }
            return;
        }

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
        var form = new StudioForm(startHidden);
        var showRegistration = ThreadPool.RegisterWaitForSingleObject(
            showSignal,
            (_, _) =>
            {
                try
                {
                    if (!form.IsDisposed)
                    {
                        form.BeginInvoke(form.RestoreFromTray);
                    }
                }
                catch (InvalidOperationException)
                {
                    // The UI is shutting down.
                }
            },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
        LogUi.Attach(form);
        try
        {
            Application.Run(form);
        }
        finally
        {
            showRegistration.Unregister(null);
        }
        AppLog.Info("Desktop", "KAI 5.1 закрыт.");
    }
}
