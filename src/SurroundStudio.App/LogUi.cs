using System.Diagnostics;
using SurroundStudio.Core;

namespace SurroundStudio.App;

internal static class LogUi
{
    public static void Attach(Form owner)
    {
        var theme = ThemePreference.IsDark ? StudioTheme.Dark : StudioTheme.Light;
        var strip = new StatusStrip
        {
            Dock = DockStyle.Bottom,
            SizingGrip = false,
            BackColor = theme.Surface,
            ForeColor = theme.Muted,
            Font = StudioUi.Body(8.5f),
            Padding = new Padding(250, 2, 12, 2)
        };
        var status = new ToolStripStatusLabel(UiText.T("Журнал: готов"))
        {
            Spring = true,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = theme.Muted
        };
        var open = new ToolStripStatusLabel(UiText.T("Открыть журнал"))
        {
            IsLink = true,
            LinkColor = theme.Accent,
            ActiveLinkColor = theme.AccentHover,
            VisitedLinkColor = theme.Accent
        };
        open.Click += (_, _) => new LogViewerForm(owner, theme).Show(owner);
        strip.Items.Add(status);
        strip.Items.Add(open);
        owner.Controls.Add(strip);
        strip.BringToFront();

        var controller = new StudioController();
        var timer = new System.Windows.Forms.Timer { Interval = 2000 };
        timer.Tick += (_, _) =>
        {
            try
            {
                // The footer represents the current state, not an old error that
                // remains in the historical log after recovery.
                var currentError = controller.GetState().LastError;
                if (string.IsNullOrWhiteSpace(currentError))
                {
                    status.Text = UiText.T("Журнал: критических ошибок нет");
                    status.ForeColor = theme.Muted;
                }
                else
                {
                    status.Text = UiText.T("Нужна проверка:") + " " + Limit(currentError, 110);
                    status.ForeColor = theme.Danger;
                }
            }
            catch
            {
                status.Text = UiText.T("Журнал временно недоступен");
                status.ForeColor = theme.Danger;
            }
        };
        timer.Start();
        owner.FormClosed += (_, _) => timer.Dispose();
    }

    private static string Limit(string value, int length) =>
        value.Length <= length ? value : value[..length] + "…";
}

internal sealed class LogViewerForm : Form
{
    private readonly StudioTheme _theme;
    private readonly TextBox _text;
    private readonly Label _path;

    public LogViewerForm(Form owner, StudioTheme theme)
    {
        _theme = theme;
        Text = UiText.T("Журнал KAI 5.1");
        Owner = owner;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(720, 480);
        Size = new Size(920, 620);
        BackColor = theme.Background;
        ForeColor = theme.Text;
        Font = StudioUi.Body();
        AutoScaleMode = AutoScaleMode.Dpi;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(20),
            BackColor = theme.Background
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 1 };
        var title = StudioUi.Label(theme, UiText.T("Журнал работы"), theme.Text, 18, FontStyle.Bold);
        title.Font = StudioUi.Heading(18);
        _path = StudioUi.Label(theme, AppLog.Path, theme.Muted, 8.5f);
        _path.MaximumSize = new Size(850, 44);
        header.Controls.Add(title);
        header.Controls.Add(_path);
        root.Controls.Add(header);

        _text = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = theme.Surface,
            ForeColor = theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Cascadia Mono", 9, FontStyle.Regular, GraphicsUnit.Point),
            Margin = new Padding(0, 14, 0, 12)
        };
        root.Controls.Add(_text);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true
        };
        var refresh = StudioUi.Button(theme, UiText.T("Обновить"), true);
        var copy = StudioUi.Button(theme, UiText.T("Копировать"));
        var openFile = StudioUi.Button(theme, UiText.T("Открыть файл"));
        var clear = StudioUi.Button(theme, UiText.T("Очистить"));
        var close = StudioUi.Button(theme, UiText.T("Закрыть"));
        refresh.Click += (_, _) => RefreshLog();
        copy.Click += (_, _) =>
        {
            if (_text.TextLength > 0)
            {
                Clipboard.SetText(_text.Text);
            }
        };
        openFile.Click += (_, _) =>
        {
            try
            {
                if (!File.Exists(AppLog.Path))
                {
                    AppLog.Info("Journal", "Файл журнала создан по запросу пользователя.");
                }
                Process.Start(new ProcessStartInfo(AppLog.Path) { UseShellExecute = true });
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, UiText.T("Журнал KAI 5.1"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        clear.Click += (_, _) =>
        {
            if (MessageBox.Show(
                    this,
                    UiText.T("Очистить журнал KAI 5.1?"),
                    UiText.T("Журнал"),
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
            {
                AppLog.Clear();
                RefreshLog();
            }
        };
        close.Click += (_, _) => Close();
        actions.Controls.Add(refresh);
        actions.Controls.Add(copy);
        actions.Controls.Add(openFile);
        actions.Controls.Add(clear);
        actions.Controls.Add(close);
        root.Controls.Add(actions);
        Controls.Add(root);
        Shown += (_, _) => RefreshLog();
    }

    private void RefreshLog()
    {
        _text.Text = AppLog.ReadTail(1000);
        _text.SelectionStart = _text.TextLength;
        _text.ScrollToCaret();
        _path.Text = AppLog.Path;
        _path.ForeColor = _theme.Muted;
    }
}
