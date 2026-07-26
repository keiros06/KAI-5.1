namespace SurroundStudio.App;

internal sealed partial class StudioForm
{
    private NotifyIcon? _trayIcon;
    private ContextMenuStrip? _trayMenu;
    private Icon? _ownedTrayIcon;
    private bool _exitRequested;
    private bool _startHidden;
    private bool _trayNoticeShown;

    internal void RestoreFromTray()
    {
        if (IsDisposed)
        {
            return;
        }
        Show();
        ShowInTaskbar = true;
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        Activate();
        BringToFront();
    }

    private void InitializeTray()
    {
        _ownedTrayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        _trayMenu = new ContextMenuStrip();
        _trayMenu.Items.Add(UiText.T("Открыть KAI 5.1"), null, (_, _) => RestoreFromTray());
        _trayMenu.Items.Add(UiText.T("Завершить KAI 5.1"), null, (_, _) => ExitFromTray());
        _trayIcon = new NotifyIcon
        {
            Text = "KAI 5.1",
            Icon = _ownedTrayIcon ?? SystemIcons.Application,
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void HideToTray(bool showNotice = true)
    {
        Hide();
        ShowInTaskbar = false;
        if (showNotice && !_trayNoticeShown && _trayIcon is not null)
        {
            _trayNoticeShown = true;
            _trayIcon.ShowBalloonTip(
                2500,
                "KAI 5.1",
                UiText.T("KAI 5.1 продолжает работать в области уведомлений."),
                ToolTipIcon.Info);
        }
    }

    private void ExitFromTray()
    {
        _exitRequested = true;
        Close();
    }

    private void DisposeTray()
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
        _trayMenu?.Dispose();
        _trayMenu = null;
        _ownedTrayIcon?.Dispose();
        _ownedTrayIcon = null;
    }
}
