namespace SurroundStudio.App;

internal static class UiTheme
{
    public static readonly Color Background = Color.FromArgb(12, 17, 22);
    public static readonly Color Sidebar = Color.FromArgb(17, 24, 31);
    public static readonly Color Card = Color.FromArgb(23, 32, 40);
    public static readonly Color CardAlt = Color.FromArgb(29, 41, 51);
    public static readonly Color Border = Color.FromArgb(48, 67, 78);
    public static readonly Color Text = Color.FromArgb(239, 244, 242);
    public static readonly Color Muted = Color.FromArgb(153, 172, 177);
    public static readonly Color Accent = Color.FromArgb(238, 174, 64);
    public static readonly Color AccentDark = Color.FromArgb(194, 126, 34);
    public static readonly Color Success = Color.FromArgb(103, 210, 151);
    public static readonly Color Danger = Color.FromArgb(242, 111, 104);

    public static Font Body(float size = 9.5f, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI Variable Text", size, style, GraphicsUnit.Point);

    public static Font Heading(float size = 15f, FontStyle style = FontStyle.Bold) =>
        new("Bahnschrift", size, style, GraphicsUnit.Point);

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            AutoSize = true,
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : CardAlt,
            ForeColor = primary ? Color.FromArgb(22, 18, 10) : Text,
            Font = Body(9.5f, FontStyle.Bold),
            Padding = new Padding(12, 7, 12, 7),
            Margin = new Padding(4),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(248, 190, 83) : Color.FromArgb(38, 53, 64);
        return button;
    }

    public static Label Label(string text, Color? color = null, float size = 9.5f, FontStyle style = FontStyle.Regular) => new()
    {
        AutoSize = true,
        Text = text,
        ForeColor = color ?? Text,
        Font = Body(size, style),
        Margin = new Padding(0, 3, 0, 3)
    };

    public static TableLayoutPanel CardPanel(string title, string? subtitle = null)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Card,
            ColumnCount = 1,
            RowCount = 0,
            Width = 860,
            Padding = new Padding(18),
            Margin = new Padding(0, 0, 0, 14)
        };
        panel.Controls.Add(Label(title, Text, 12, FontStyle.Bold));
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            var subtitleLabel = Label(subtitle, Muted, 9);
            subtitleLabel.MaximumSize = new Size(810, 0);
            panel.Controls.Add(subtitleLabel);
        }

        return panel;
    }

    public static NumericUpDown Number(decimal minimum, decimal maximum, decimal increment, int decimals = 1)
    {
        return new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Increment = increment,
            DecimalPlaces = decimals,
            Width = 92,
            BackColor = Background,
            ForeColor = Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = Body(9.5f),
            TextAlign = HorizontalAlignment.Right,
            Margin = new Padding(6)
        };
    }
}
