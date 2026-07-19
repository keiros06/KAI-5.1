using System.Drawing.Drawing2D;
using System.Globalization;
using System.ComponentModel;
using SurroundStudio.Core;

namespace SurroundStudio.App;

internal sealed record StudioTheme(
    Color Background,
    Color Sidebar,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color Text,
    Color Muted,
    Color Accent,
    Color AccentHover,
    Color AccentText,
    Color Success,
    Color Danger)
{
    public static StudioTheme Light { get; } = new(
        Color.FromArgb(247, 239, 233),
        Color.FromArgb(241, 226, 220),
        Color.FromArgb(255, 251, 247),
        Color.FromArgb(246, 232, 226),
        Color.FromArgb(221, 199, 191),
        Color.FromArgb(73, 57, 62),
        Color.FromArgb(127, 106, 112),
        Color.FromArgb(198, 112, 129),
        Color.FromArgb(177, 82, 104),
        Color.White,
        Color.FromArgb(83, 126, 102),
        Color.FromArgb(178, 73, 83));

    public static StudioTheme Dark { get; } = new(
        Color.FromArgb(55, 48, 51),
        Color.FromArgb(63, 53, 57),
        Color.FromArgb(72, 62, 66),
        Color.FromArgb(82, 69, 74),
        Color.FromArgb(116, 94, 102),
        Color.FromArgb(250, 241, 237),
        Color.FromArgb(207, 185, 190),
        Color.FromArgb(224, 145, 160),
        Color.FromArgb(239, 169, 181),
        Color.FromArgb(54, 39, 45),
        Color.FromArgb(155, 190, 166),
        Color.FromArgb(239, 148, 153));
}

internal static class ThemePreference
{
    private static readonly string PreferencePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SurroundStudio",
        "ui-theme.txt");

    public static string Current { get; private set; } = Read();

    public static bool IsDark => Current == "dark";

    public static void Save(string theme)
    {
        Current = theme == "dark" ? "dark" : "light";
        Directory.CreateDirectory(Path.GetDirectoryName(PreferencePath)!);
        File.WriteAllText(PreferencePath, Current);
    }

    private static string Read()
    {
        try
        {
            return File.Exists(PreferencePath) &&
                   File.ReadAllText(PreferencePath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase)
                ? "dark"
                : "light";
        }
        catch
        {
            return "light";
        }
    }
}

internal static class StudioUi
{
    public static Font Body(float size = 10f, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Font Heading(float size = 16, FontStyle style = FontStyle.Bold) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Label Label(
        StudioTheme theme,
        string text,
        Color? color = null,
        float size = 9.5f,
        FontStyle style = FontStyle.Regular) => new()
    {
        AutoSize = true,
        Text = UiText.T(text),
        ForeColor = color ?? theme.Text,
        Font = Body(size, style),
        Margin = new Padding(0, 3, 0, 3)
    };

    public static StudioButton Button(StudioTheme theme, string text, bool primary = false) =>
        new(theme, text, primary);

    public static NumericUpDown Number(
        StudioTheme theme,
        decimal minimum,
        decimal maximum,
        decimal increment,
        int decimals = 1) => new()
    {
        Minimum = minimum,
        Maximum = maximum,
        Increment = increment,
        DecimalPlaces = decimals,
        Width = 96,
        BackColor = theme.Surface,
        ForeColor = theme.Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = Body(9.5f),
        TextAlign = HorizontalAlignment.Right,
        Margin = new Padding(6)
    };

    public static StudioNumber NumberField(
        StudioTheme theme,
        decimal minimum,
        decimal maximum,
        decimal increment,
        int decimals = 1) => new(theme)
    {
        Minimum = minimum,
        Maximum = maximum,
        Increment = increment,
        DecimalPlaces = decimals,
        Margin = new Padding(6)
    };

    public static RoundedCard Card(
        StudioTheme theme,
        string title,
        string? subtitle = null)
    {
        var card = new RoundedCard(theme)
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 0,
            Padding = new Padding(20),
            Margin = new Padding(0, 0, 0, 14)
        };
        card.Controls.Add(Label(theme, title, theme.Text, 12, FontStyle.Bold));
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var description = Label(theme, subtitle, theme.Muted, 9);
            description.MaximumSize = new Size(900, 0);
            card.Controls.Add(description);
        }
        return card;
    }

    public static void StyleGrid(DataGridView grid, StudioTheme theme)
    {
        grid.BackgroundColor = theme.Surface;
        grid.GridColor = theme.Border;
        grid.BorderStyle = BorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = theme.SurfaceAlt;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = theme.Text;
        grid.DefaultCellStyle.BackColor = theme.Surface;
        grid.DefaultCellStyle.ForeColor = theme.Text;
        grid.DefaultCellStyle.SelectionBackColor = theme.Accent;
        grid.DefaultCellStyle.SelectionForeColor = theme.AccentText;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.RowHeadersVisible = false;
        grid.Font = Body(9);
    }

    public static GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        var diameter = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class ResponsivePagePanel : Panel
{
    private const int MaximumContentWidth = 1420;
    private readonly List<(Control Control, bool FullWidth)> _blocks = new();
    private bool _arranging;

    public ResponsivePagePanel(StudioTheme theme)
    {
        Dock = DockStyle.Fill;
        AutoScroll = true;
        BackColor = theme.Background;
        DoubleBuffered = true;
        Padding = Padding.Empty;
    }

    public void AddBlock(Control control, bool fullWidth = false)
    {
        _blocks.Add((control, fullWidth));
        Controls.Add(control);
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs eventArgs)
    {
        base.OnLayout(eventArgs);
        if (_arranging || ClientSize.Width <= 0)
        {
            return;
        }

        _arranging = true;
        try
        {
            var gutter = ClientSize.Width < 820 ? 20 : 32;
            var available = Math.Max(480, ClientSize.Width - gutter * 2 - (VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0));
            var contentWidth = Math.Min(MaximumContentWidth, available);
            var contentLeft = Math.Max(gutter, (ClientSize.Width - contentWidth) / 2);
            var gap = 18;
            var twoColumns = contentWidth >= 1080;
            var columnWidth = twoColumns ? (contentWidth - gap) / 2 : contentWidth;
            var leftY = 28;
            var rightY = 28;
            var scroll = AutoScrollPosition;

            foreach (var block in _blocks)
            {
                var isFull = block.FullWidth || !twoColumns;
                var width = isFull ? contentWidth : columnWidth;
                var y = isFull ? Math.Max(leftY, rightY) : Math.Min(leftY, rightY);
                var x = contentLeft;
                if (!isFull && rightY < leftY)
                {
                    x += columnWidth + gap;
                }

                block.Control.MinimumSize = new Size(width, 0);
                block.Control.MaximumSize = new Size(width, 0);
                var preferredHeight = Math.Max(1, block.Control.GetPreferredSize(new Size(width, 0)).Height);
                block.Control.SetBounds(x + scroll.X, y + scroll.Y, width, preferredHeight);

                if (isFull)
                {
                    leftY = rightY = y + preferredHeight + gap;
                }
                else if (x == contentLeft)
                {
                    leftY = y + preferredHeight + gap;
                }
                else
                {
                    rightY = y + preferredHeight + gap;
                }
            }

            var virtualWidth = Math.Min(
                ClientSize.Width,
                contentLeft + contentWidth + gutter + (VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0));
            AutoScrollMinSize = new Size(virtualWidth, Math.Max(leftY, rightY) + 18);
        }
        finally
        {
            _arranging = false;
        }
    }
}

internal sealed class StudioSlider : Control
{
    private readonly StudioTheme _theme;
    private int _minimum;
    private int _maximum = 100;
    private int _value;

    public StudioSlider(StudioTheme theme)
    {
        _theme = theme;
        Height = 34;
        MinimumSize = new Size(120, 34);
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public event EventHandler? ValueChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_maximum < value) _maximum = value;
            Value = _value;
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(value, _minimum);
            Value = _value;
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            var next = Math.Clamp(value, _minimum, _maximum);
            if (_value == next) return;
            _value = next;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var centerY = Height / 2;
        var track = new Rectangle(9, centerY - 3, Math.Max(1, Width - 18), 6);
        var ratio = _maximum == _minimum ? 0d : (double)(_value - _minimum) / (_maximum - _minimum);
        var knobX = track.Left + (int)Math.Round(track.Width * ratio);
        using var basePath = StudioUi.RoundedPath(track, 3);
        using var baseBrush = new SolidBrush(_theme.Border);
        e.Graphics.FillPath(baseBrush, basePath);
        if (knobX > track.Left)
        {
            var filled = new Rectangle(track.Left, track.Top, knobX - track.Left, track.Height);
            using var fillPath = StudioUi.RoundedPath(filled, 3);
            using var fillBrush = new SolidBrush(_theme.Accent);
            e.Graphics.FillPath(fillBrush, fillPath);
        }
        using var haloBrush = new SolidBrush(Color.FromArgb(Focused ? 45 : 22, _theme.Accent));
        using var knobBrush = new SolidBrush(_theme.Accent);
        e.Graphics.FillEllipse(haloBrush, knobX - 10, centerY - 10, 20, 20);
        e.Graphics.FillEllipse(knobBrush, knobX - 6, centerY - 6, 12, 12);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        Capture = true;
        SetFromX(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left) SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Left or Keys.Down) Value--;
        if (e.KeyCode is Keys.Right or Keys.Up) Value++;
    }

    private void SetFromX(int x)
    {
        var ratio = Math.Clamp((double)(x - 9) / Math.Max(1, Width - 18), 0, 1);
        Value = _minimum + (int)Math.Round((_maximum - _minimum) * ratio);
    }
}

internal sealed class GraphicEqBandControl : Control
{
    private readonly StudioTheme _theme;
    private readonly string _frequencyLabel;
    private double _gainDb;

    public GraphicEqBandControl(StudioTheme theme, string frequencyLabel)
    {
        _theme = theme;
        _frequencyLabel = frequencyLabel;
        Height = 220;
        MinimumSize = new Size(48, 190);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleName = string.Format(UiText.T("Полоса эквалайзера {0} Гц"), frequencyLabel);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public event EventHandler? ValueChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double GainDb
    {
        get => _gainDb;
        set
        {
            var next = Math.Round(Math.Clamp(value, -12, 12), 1);
            if (Math.Abs(_gainDb - next) < 0.001) return;
            _gainDb = next;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var railTop = 32;
        var railBottom = Math.Max(railTop + 50, Height - 42);
        var railX = Width / 2;
        var zeroY = (railTop + railBottom) / 2;
        var knobY = GainToY(_gainDb, railTop, railBottom);

        var valueText = _gainDb > 0.001 ? $"+{_gainDb:0.0}" : $"{_gainDb:0.0}";
        using var valueFont = StudioUi.Body(8.4f, FontStyle.Bold);
        using var frequencyFont = StudioUi.Body(8.5f, FontStyle.Bold);
        using var valueBrush = new SolidBrush(_gainDb == 0 ? _theme.Muted : _theme.Accent);
        using var textBrush = new SolidBrush(_theme.Text);
        using var mutedPen = new Pen(_theme.Border, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var accentPen = new Pen(_theme.Accent, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var zeroPen = new Pen(Color.FromArgb(130, _theme.Muted), 1);
        using var knobBrush = new SolidBrush(_theme.Accent);
        using var haloBrush = new SolidBrush(Color.FromArgb(Focused ? 50 : 24, _theme.Accent));

        var valueSize = e.Graphics.MeasureString(valueText, valueFont);
        e.Graphics.DrawString(valueText, valueFont, valueBrush, (Width - valueSize.Width) / 2, 4);
        e.Graphics.DrawLine(mutedPen, railX, railTop, railX, railBottom);
        e.Graphics.DrawLine(zeroPen, railX - 11, zeroY, railX + 11, zeroY);
        if (Math.Abs(knobY - zeroY) > 1)
        {
            e.Graphics.DrawLine(accentPen, railX, zeroY, railX, knobY);
        }
        e.Graphics.FillEllipse(haloBrush, railX - 11, knobY - 11, 22, 22);
        e.Graphics.FillEllipse(knobBrush, railX - 7, knobY - 7, 14, 14);

        var frequencySize = e.Graphics.MeasureString(_frequencyLabel, frequencyFont);
        e.Graphics.DrawString(_frequencyLabel, frequencyFont, textBrush,
            (Width - frequencySize.Width) / 2, Height - 29);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        Capture = true;
        SetFromY(e.Y);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && e.Button == MouseButtons.Left) SetFromY(e.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Up or Keys.Right) GainDb += e.Shift ? 1 : 0.5;
        if (e.KeyCode is Keys.Down or Keys.Left) GainDb -= e.Shift ? 1 : 0.5;
        if (e.KeyCode == Keys.Home) GainDb = 0;
    }

    private void SetFromY(int y)
    {
        var top = 32;
        var bottom = Math.Max(top + 50, Height - 42);
        var ratio = 1 - Math.Clamp((double)(y - top) / Math.Max(1, bottom - top), 0, 1);
        GainDb = Math.Round((-12 + ratio * 24) * 2) / 2;
    }

    private static int GainToY(double gain, int top, int bottom)
    {
        var ratio = (12 - gain) / 24;
        return top + (int)Math.Round((bottom - top) * ratio);
    }
}

internal sealed class SixChannelMeter : Control
{
    private readonly StudioTheme _theme;
    private readonly float[] _levels = new float[6];
    private readonly float[] _peaks = new float[6];
    private readonly int[] _peakHold = new int[6];
    private string[] _labels = { "FL", "FR", "C", "LFE", "RL", "RR" };
    private bool _available;

    public SixChannelMeter(StudioTheme theme)
    {
        _theme = theme;
        Height = 190;
        MinimumSize = new Size(420, 190);
        AccessibleName = UiText.T("Поканальные уровни аудиовыхода");
        AccessibleRole = AccessibleRole.Indicator;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void SetLayout(bool sideSurrounds)
    {
        _labels = sideSurrounds
            ? new[] { "FL", "FR", "C", "LFE", "SL", "SR" }
            : new[] { "FL", "FR", "C", "LFE", "RL", "RR" };
        Invalidate();
    }

    public void Push(IReadOnlyList<float> values, bool available)
    {
        _available = available;
        for (var index = 0; index < _levels.Length; index++)
        {
            var target = available && index < values.Count ? Math.Clamp(values[index], 0, 1) : 0;
            _levels[index] = target >= _levels[index]
                ? _levels[index] + (target - _levels[index]) * 0.76f
                : Math.Max(target, _levels[index] - 0.035f);

            if (target >= _peaks[index])
            {
                _peaks[index] = target;
                _peakHold[index] = 10;
            }
            else if (_peakHold[index] > 0)
            {
                _peakHold[index]--;
            }
            else
            {
                _peaks[index] = Math.Max(_levels[index], _peaks[index] - 0.018f);
            }
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var scale = DeviceDpi / 96f;
        int S(float value) => Math.Max(1, (int)Math.Round(value * scale));
        var outerPadding = S(8);
        var gap = S(12);
        var availableWidth = Width - outerPadding * 2 - gap * 5;
        var columnWidth = Math.Max(S(48), availableWidth / 6);
        var meterTop = S(28);
        var meterBottom = Height - S(38);
        var meterHeight = Math.Max(S(68), meterBottom - meterTop);

        for (var index = 0; index < 6; index++)
        {
            var columnX = outerPadding + index * (columnWidth + gap);
            var barWidth = Math.Clamp(columnWidth - S(24), S(22), S(56));
            var barX = columnX + (columnWidth - barWidth) / 2;
            var track = new Rectangle(barX, meterTop, barWidth, meterHeight);
            using var trackPath = StudioUi.RoundedPath(track, Math.Max(3, barWidth / 3));
            using var trackBrush = new SolidBrush(_theme.SurfaceAlt);
            e.Graphics.FillPath(trackBrush, trackPath);

            foreach (var marker in new[] { 0.25f, 0.5f, 0.75f })
            {
                var markerY = track.Bottom - (int)(track.Height * marker);
                using var markerPen = new Pen(Color.FromArgb(80, _theme.Border));
                e.Graphics.DrawLine(markerPen, track.Left + S(4), markerY, track.Right - S(4), markerY);
            }

            var fillHeight = Math.Max(0, (int)Math.Round(track.Height * _levels[index]));
            if (fillHeight > 0)
            {
                var fillBounds = new Rectangle(track.Left, track.Bottom - fillHeight, track.Width, fillHeight);
                var fillRadius = Math.Max(1, Math.Min(barWidth / 3, fillHeight / 2));
                using var fillPath = StudioUi.RoundedPath(fillBounds, fillRadius);
                var fillColor = _levels[index] > 0.92f ? _theme.Danger : _theme.Accent;
                using var fillBrush = new LinearGradientBrush(fillBounds, _theme.Accent, fillColor, LinearGradientMode.Vertical);
                e.Graphics.FillPath(fillBrush, fillPath);
            }

            if (_peaks[index] > 0.001f)
            {
                var peakY = track.Bottom - (int)Math.Round(track.Height * _peaks[index]);
                using var peakPen = new Pen(_peaks[index] > 0.92f ? _theme.Danger : _theme.AccentText, Math.Max(1, S(1.5f)));
                e.Graphics.DrawLine(peakPen, track.Left + S(3), peakY, track.Right - S(3), peakY);
            }

            var dbText = _available ? ToDb(_levels[index]) : "—";
            TextRenderer.DrawText(
                e.Graphics,
                dbText,
                StudioUi.Body(8.2f),
                new Rectangle(columnX, 0, columnWidth, S(23)),
                _theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(
                e.Graphics,
                _labels[index],
                StudioUi.Body(9.2f, FontStyle.Bold),
                new Rectangle(columnX, meterBottom + S(8), columnWidth, S(24)),
                _theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private static string ToDb(float value)
    {
        if (value <= 0.001f) return "−∞";
        var db = Math.Max(-60, 20 * Math.Log10(value));
        return $"{db:0} dB";
    }
}

internal sealed class StudioNumber : UserControl
{
    private readonly StudioTheme _theme;
    private readonly TextBox _editor;
    private decimal _minimum;
    private decimal _maximum = 100;
    private decimal _increment = 1;
    private int _decimalPlaces = 1;
    private decimal _value;
    private bool _updating;

    public StudioNumber(StudioTheme theme)
    {
        _theme = theme;
        Width = 106;
        Height = 36;
        MinimumSize = new Size(82, 36);
        Padding = new Padding(10, 8, 10, 6);
        BackColor = theme.SurfaceAlt;
        DoubleBuffered = true;
        _editor = new TextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = theme.SurfaceAlt,
            ForeColor = theme.Text,
            Font = StudioUi.Body(9.5f),
            TextAlign = HorizontalAlignment.Right
        };
        _editor.KeyDown += EditorKeyDown;
        _editor.Leave += (_, _) => CommitText();
        _editor.MouseWheel += (_, e) => Nudge(e.Delta > 0 ? 1 : -1);
        Controls.Add(_editor);
        Resize += (_, _) => UpdateShape();
        UpdateText();
    }

    public event EventHandler? ValueChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Minimum { get => _minimum; set { _minimum = value; Value = _value; } }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Maximum { get => _maximum; set { _maximum = Math.Max(value, _minimum); Value = _value; } }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Increment { get => _increment; set => _increment = Math.Max(0.0001m, value); }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int DecimalPlaces { get => _decimalPlaces; set { _decimalPlaces = Math.Clamp(value, 0, 6); UpdateText(); } }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public decimal Value
    {
        get => _value;
        set
        {
            var next = Math.Clamp(value, _minimum, _maximum);
            if (_value == next)
            {
                UpdateText();
                return;
            }
            _value = next;
            UpdateText();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = StudioUi.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 8);
        using var pen = new Pen(_editor.Focused ? _theme.Accent : _theme.Border, _editor.Focused ? 1.5f : 1f);
        e.Graphics.DrawPath(pen, path);
    }

    private void EditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Up or Keys.Add)
        {
            Nudge(1);
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode is Keys.Down or Keys.Subtract)
        {
            Nudge(-1);
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Enter)
        {
            CommitText();
            e.SuppressKeyPress = true;
        }
    }

    private void Nudge(int direction) => Value += _increment * direction;

    private void CommitText()
    {
        if (decimal.TryParse(_editor.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed) ||
            decimal.TryParse(_editor.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
        {
            Value = parsed;
        }
        else
        {
            UpdateText();
        }
    }

    private void UpdateText()
    {
        if (_updating) return;
        _updating = true;
        _editor.Text = _value.ToString($"F{_decimalPlaces}", CultureInfo.CurrentCulture);
        _updating = false;
        Invalidate();
    }

    private void UpdateShape()
    {
        if (Width <= 2 || Height <= 2) return;
        using var path = StudioUi.RoundedPath(new Rectangle(0, 0, Width, Height), 8);
        Region?.Dispose();
        Region = new Region(path);
    }
}

internal sealed class StudioSelect : Control
{
    private readonly StudioTheme _theme;
    private readonly List<(string Value, string Text)> _items = new();
    private int _selectedIndex = -1;
    private ContextMenuStrip? _activeMenu;

    public StudioSelect(StudioTheme theme)
    {
        _theme = theme;
        Height = 38;
        MinimumSize = new Size(140, 38);
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public event EventHandler? SelectedIndexChanged;
    public event EventHandler? SelectedValueChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var next = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
            if (_selectedIndex == next) return;
            _selectedIndex = next;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            SelectedValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? SelectedValue
    {
        get => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex].Value : null;
        set
        {
            var index = _items.FindIndex(item => item.Value.Equals(value, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) SelectedIndex = index;
        }
    }

    public void SetItems(IEnumerable<(string Value, string Text)> items)
    {
        var previous = SelectedValue;
        _items.Clear();
        _items.AddRange(items);
        _selectedIndex = -1;
        SelectedValue = previous;
        if (_selectedIndex < 0 && _items.Count > 0) _selectedIndex = 0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = StudioUi.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 9);
        using var fill = new SolidBrush(_theme.SurfaceAlt);
        using var pen = new Pen(Focused ? _theme.Accent : _theme.Border, Focused ? 1.5f : 1f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
        var display = _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex].Text : string.Empty;
        TextRenderer.DrawText(e.Graphics, display, StudioUi.Body(9.5f), new Rectangle(12, 0, Math.Max(0, Width - 43), Height), _theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        using var arrowPen = new Pen(_theme.Muted, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawLines(arrowPen, new[] { new Point(Width - 25, 16), new Point(Width - 20, 21), new Point(Width - 15, 16) });
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Focus();
        ShowMenu();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Space or Keys.Enter) ShowMenu();
        else if (e.KeyCode == Keys.Up) SelectedIndex = Math.Max(0, SelectedIndex - 1);
        else if (e.KeyCode == Keys.Down) SelectedIndex = Math.Min(_items.Count - 1, SelectedIndex + 1);
    }

    private void ShowMenu()
    {
        if (_items.Count == 0) return;
        if (_activeMenu is { IsDisposed: false, Visible: true }) return;
        _activeMenu?.Dispose();
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            BackColor = _theme.Surface,
            ForeColor = _theme.Text,
            Font = StudioUi.Body(9.5f),
            Renderer = new StudioMenuRenderer(_theme)
        };
        for (var index = 0; index < _items.Count; index++)
        {
            var itemIndex = index;
            var item = new ToolStripMenuItem(_items[index].Text)
            {
                Checked = index == _selectedIndex,
                AutoSize = false,
                Width = Math.Max(Width, 180),
                Height = 36
            };
            item.Click += (_, _) => SelectedIndex = itemIndex;
            menu.Items.Add(item);
        }
        _activeMenu = menu;
        menu.Closed += (_, _) =>
        {
            // Disposing a ContextMenuStrip inside its own click/close message
            // makes WinForms' modal menu filter touch a disposed native handle.
            if (!ReferenceEquals(_activeMenu, menu) || IsDisposed || !IsHandleCreated)
            {
                return;
            }
            BeginInvoke((Action)(() =>
            {
                if (ReferenceEquals(_activeMenu, menu)) _activeMenu = null;
                menu.Dispose();
            }));
        };
        menu.Show(this, new Point(0, Height + 3));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            var menu = _activeMenu;
            _activeMenu = null;
            if (menu is { IsDisposed: false })
            {
                menu.Close(ToolStripDropDownCloseReason.CloseCalled);
                menu.Dispose();
            }
        }
        base.Dispose(disposing);
    }

    private sealed class StudioMenuRenderer(StudioTheme theme) : ToolStripProfessionalRenderer(new StudioColorTable(theme))
    {
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            using var brush = new SolidBrush(theme.Accent);
            e.Graphics.FillEllipse(brush, e.ImageRectangle.Left + 3, e.ImageRectangle.Top + 3, 8, 8);
        }
    }

    private sealed class StudioColorTable(StudioTheme theme) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => theme.Surface;
        public override Color ImageMarginGradientBegin => theme.Surface;
        public override Color ImageMarginGradientMiddle => theme.Surface;
        public override Color ImageMarginGradientEnd => theme.Surface;
        public override Color MenuItemSelected => theme.SurfaceAlt;
        public override Color MenuItemBorder => theme.Border;
        public override Color MenuBorder => theme.Border;
    }
}

internal sealed class RoomLayoutVisual : Control
{
    private readonly StudioTheme _theme;
    private Dictionary<string, ChannelCalibration> _channels = ChannelCalibration.CreateDefaults();
    private bool _side;

    public RoomLayoutVisual(StudioTheme theme)
    {
        _theme = theme;
        MinimumSize = new Size(520, 260);
        AccessibleName = "Схема расположения колонок";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void SetConfiguration(IReadOnlyDictionary<string, ChannelCalibration> channels, bool side)
    {
        _channels = channels.ToDictionary(x => x.Key, x => new ChannelCalibration { TrimDb = x.Value.TrimDb, DistanceMeters = x.Value.DistanceMeters }, StringComparer.OrdinalIgnoreCase);
        _side = side;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var room = new Rectangle(12, 10, Width - 25, Height - 21);
        using var roomBrush = new SolidBrush(_theme.SurfaceAlt);
        using var border = new Pen(_theme.Border, 1.2f);
        e.Graphics.FillRectangle(roomBrush, room);
        e.Graphics.DrawRectangle(border, room);
        var listener = new Point(room.Left + room.Width / 2, room.Top + (int)(room.Height * .62));
        using var listenerBrush = new SolidBrush(_theme.Accent);
        e.Graphics.FillEllipse(listenerBrush, listener.X - 10, listener.Y - 10, 20, 20);
        TextRenderer.DrawText(e.Graphics, "YOU", StudioUi.Body(8, FontStyle.Bold), new Rectangle(listener.X - 30, listener.Y + 12, 60, 20), _theme.Text, TextFormatFlags.HorizontalCenter);
        var positions = new Dictionary<string, Point>
        {
            ["FL"] = new(room.Left + 75, room.Top + 45), ["C"] = new(room.Left + room.Width / 2, room.Top + 35),
            ["FR"] = new(room.Right - 75, room.Top + 45), ["SUB"] = new(room.Left + 55, room.Top + room.Height / 2),
            ["RL"] = _side ? new(room.Left + 42, listener.Y) : new(room.Left + 95, room.Bottom - 48),
            ["RR"] = _side ? new(room.Right - 42, listener.Y) : new(room.Right - 95, room.Bottom - 48)
        };
        foreach (var item in positions)
        {
            var data = _channels.TryGetValue(item.Key, out var value) ? value : new ChannelCalibration();
            using var line = new Pen(Color.FromArgb(115, _theme.Accent), 1.2f) { DashStyle = DashStyle.Dash };
            e.Graphics.DrawLine(line, listener, item.Value);
            var box = new Rectangle(item.Value.X - 42, item.Value.Y - 20, 84, 40);
            using var boxBrush = new SolidBrush(_theme.Surface);
            e.Graphics.FillRectangle(boxBrush, box);
            e.Graphics.DrawRectangle(border, box);
            TextRenderer.DrawText(e.Graphics, item.Key, StudioUi.Body(9, FontStyle.Bold), new Rectangle(box.X, box.Y + 2, box.Width, 17), _theme.Text, TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(e.Graphics, $"{data.DistanceMeters:0.00} м · {data.TrimDb:+0.0;-0.0;0.0} dB", StudioUi.Body(7.5f), new Rectangle(box.X - 12, box.Y + 19, box.Width + 24, 17), _theme.Muted, TextFormatFlags.HorizontalCenter);
        }
    }
}

internal sealed class RoundedCard : TableLayoutPanel
{
    private readonly StudioTheme _theme;

    public RoundedCard(StudioTheme theme)
    {
        _theme = theme;
        BackColor = theme.Surface;
        DoubleBuffered = true;
        Resize += (_, _) => UpdateShape();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = StudioUi.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 11);
        using var pen = new Pen(_theme.Border);
        e.Graphics.DrawPath(pen, path);
    }

    private void UpdateShape()
    {
        if (Width <= 2 || Height <= 2)
        {
            return;
        }
        using var path = StudioUi.RoundedPath(new Rectangle(0, 0, Width, Height), 11);
        Region?.Dispose();
        Region = new Region(path);
    }
}

internal sealed class StudioButton : Button
{
    public StudioButton(StudioTheme theme, string text, bool primary)
    {
        AutoSize = true;
        Text = UiText.T(text);
        FlatStyle = FlatStyle.Flat;
        BackColor = primary ? theme.Accent : theme.SurfaceAlt;
        ForeColor = primary ? theme.AccentText : theme.Text;
        Font = StudioUi.Body(9.5f, FontStyle.Bold);
        Padding = new Padding(13, 7, 13, 7);
        Margin = new Padding(4);
        Cursor = Cursors.Hand;
        FlatAppearance.BorderColor = primary ? theme.Accent : theme.Border;
        FlatAppearance.MouseOverBackColor = primary ? theme.AccentHover : theme.Surface;
        FlatAppearance.MouseDownBackColor = theme.AccentHover;
        Resize += (_, _) => UpdateShape();
    }

    private void UpdateShape()
    {
        if (Width <= 2 || Height <= 2)
        {
            return;
        }
        using var path = StudioUi.RoundedPath(new Rectangle(0, 0, Width, Height), 8);
        Region?.Dispose();
        Region = new Region(path);
    }
}

internal sealed class StudioToggle : CheckBox
{
    private readonly StudioTheme _theme;

    public StudioToggle(StudioTheme theme, string text)
    {
        _theme = theme;
        Text = UiText.T(text);
        AutoSize = false;
        Height = 38;
        Width = 720;
        ForeColor = theme.Text;
        Font = StudioUi.Body(9.5f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 4, 0, 3);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? _theme.Surface);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var textBounds = new Rectangle(0, 0, Math.Max(0, Width - 70), Height);
        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            textBounds,
            Enabled ? _theme.Text : _theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

        var track = new Rectangle(Width - 54, 7, 48, 24);
        using var trackPath = StudioUi.RoundedPath(track, 12);
        using var trackBrush = new SolidBrush(Checked ? _theme.Accent : _theme.Border);
        e.Graphics.FillPath(trackBrush, trackPath);
        var knobX = Checked ? track.Right - 21 : track.Left + 3;
        using var knobBrush = new SolidBrush(Checked ? _theme.AccentText : _theme.Surface);
        e.Graphics.FillEllipse(knobBrush, knobX, track.Top + 3, 18, 18);

        if (Focused && ShowFocusCues)
        {
            ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle, _theme.Accent, BackColor);
        }
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }
}
