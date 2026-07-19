using System.Drawing.Drawing2D;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace KAI.Installer;

internal sealed class LegalDialog : Form
{
    private readonly string _language;
    private readonly UiPalette _palette = UiPalette.Light;
    private readonly Panel _workspace;
    private readonly TableLayoutPanel _layout;
    private readonly LegalDocumentView _viewer;
    private readonly LegalNavButton[] _navigation;
    private readonly Label _documentTitle;
    private readonly Label _documentPosition;
    private readonly KButton _copyButton;
    private readonly System.Windows.Forms.Timer _copyFeedbackTimer;
    private readonly DocumentDefinition[] _documents;
    private int _selectedDocument;

    public LegalDialog(string language)
    {
        _language = NormalizeLanguage(language);
        _documents = CreateDocuments(_language);

        Text = L("Документы KAI 5.1", "KAI 5.1 documents", "KAI 5.1-Dokumente", "Documents KAI 5.1");
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(780, 610);
        Size = new Size(1080, 780);
        BackColor = _palette.Background;
        ForeColor = _palette.Text;
        Font = Ui.Body(9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;
        MinimizeBox = false;
        ShowIcon = false;

        _workspace = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _palette.Background
        };

        _layout = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 4,
            BackColor = _palette.Background,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _layout.Controls.Add(CreateHeader(), 0, 0);

        var navigationGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 16, 0, 8),
            BackColor = _palette.Background
        };
        navigationGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        navigationGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        navigationGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.334f));
        navigationGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _navigation = new LegalNavButton[_documents.Length];
        for (var index = 0; index < _documents.Length; index++)
        {
            var capturedIndex = index;
            var definition = _documents[index];
            var button = new LegalNavButton(_palette, index + 1, definition.NavigationTitle, definition.NavigationCaption)
            {
                Dock = DockStyle.Fill,
                Margin = index switch
                {
                    0 => new Padding(0, 0, 6, 0),
                    2 => new Padding(6, 0, 0, 0),
                    _ => new Padding(6, 0, 6, 0)
                },
                AccessibleName = definition.NavigationTitle,
                AccessibleDescription = definition.NavigationCaption
            };
            button.Click += (_, _) => SelectDocument(capturedIndex);
            navigationGrid.Controls.Add(button, index, 0);
            _navigation[index] = button;
        }
        _layout.Controls.Add(navigationGrid, 0, 1);

        var documentCard = new LegalCard(_palette)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 16),
            Padding = new Padding(1)
        };
        var documentLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = _palette.Surface
        };
        documentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        documentLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        documentLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var documentHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(28, 13, 24, 8),
            Margin = Padding.Empty,
            BackColor = _palette.SurfaceSoft
        };
        documentHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        documentHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _documentTitle = Ui.Label(string.Empty, _palette.Text, 11.2f, FontStyle.Bold, heading: true);
        _documentTitle.Anchor = AnchorStyles.Left;
        _documentTitle.AutoEllipsis = true;
        _documentPosition = Ui.Pill(string.Empty, _palette.SurfaceAlt, _palette.Muted);
        _documentPosition.Anchor = AnchorStyles.Right;
        _documentPosition.Margin = new Padding(12, 1, 0, 0);
        documentHeader.Controls.Add(_documentTitle, 0, 0);
        documentHeader.Controls.Add(_documentPosition, 1, 0);
        documentLayout.Controls.Add(documentHeader, 0, 0);

        var readingSurface = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(29, 18, 17, 22),
            Margin = Padding.Empty,
            BackColor = _palette.Surface
        };
        _viewer = new LegalDocumentView(_palette)
        {
            Dock = DockStyle.Fill,
            AccessibleName = L("Текст юридического документа", "Legal document text", "Text des Rechtsdokuments", "Texte du document juridique")
        };
        readingSurface.Controls.Add(_viewer);
        documentLayout.Controls.Add(readingSurface, 0, 1);
        documentCard.Controls.Add(documentLayout);
        _layout.Controls.Add(documentCard, 0, 2);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            BackColor = _palette.Background
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var keyboardHint = Ui.Label(
            L("←  →  переключают документы", "←  →  switch documents", "←  →  wechseln Dokumente", "←  →  changent de document"),
            _palette.Muted,
            8.6f);
        keyboardHint.Anchor = AnchorStyles.Left;
        keyboardHint.Margin = new Padding(0, 8, 0, 0);
        footer.Controls.Add(keyboardHint, 0, 0);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
            BackColor = _palette.Background
        };
        _copyButton = Ui.Button(L("Копировать документ", "Copy document", "Dokument kopieren", "Copier le document"), false, _palette);
        _copyButton.Margin = new Padding(0, 0, 8, 0);
        var closeButton = Ui.Button(L("Закрыть", "Close", "Schließen", "Fermer"), true, _palette);
        closeButton.Margin = Padding.Empty;
        closeButton.DialogResult = DialogResult.Cancel;
        _copyButton.Click += CopyCurrentDocument;
        closeButton.Click += (_, _) => Close();
        actions.Controls.Add(_copyButton);
        actions.Controls.Add(closeButton);
        footer.Controls.Add(actions, 1, 0);
        _layout.Controls.Add(footer, 0, 3);

        _workspace.Controls.Add(_layout);
        Controls.Add(_workspace);

        _copyFeedbackTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _copyFeedbackTimer.Tick += (_, _) =>
        {
            _copyFeedbackTimer.Stop();
            _copyButton.Text = L("Копировать документ", "Copy document", "Dokument kopieren", "Copier le document");
        };

        AcceptButton = closeButton;
        CancelButton = closeButton;
        Resize += (_, _) => LayoutWorkspace();
        Shown += (_, _) =>
        {
            LayoutWorkspace();
            _viewer.Focus();
        };
        KeyDown += HandleNavigationKeys;

        SelectDocument(0);
        LayoutWorkspace();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _copyFeedbackTimer.Dispose();
        base.Dispose(disposing);
    }

    private Control CreateHeader()
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            BackColor = _palette.Background
        };

        var eyebrow = Ui.Pill("KAI 5.1  •  LEGAL", _palette.SurfaceAlt, _palette.AccentHover);
        eyebrow.Margin = new Padding(0, 0, 0, 8);
        header.Controls.Add(eyebrow);

        var title = Ui.Label(
            L("Документы и безопасность", "Documents and safety", "Dokumente und Sicherheit", "Documents et sécurité"),
            _palette.Text,
            18f,
            FontStyle.Bold,
            heading: true);
        title.Margin = new Padding(0, 0, 0, 4);
        header.Controls.Add(title);

        var description = Ui.Wrap(
            L(
                "Прочитайте условия, сведения о данных и сторонних компонентах до принятия. Текст оформлен для спокойного чтения; ограничения действуют только в пределах применимого права.",
                "Review the terms, data practices and third-party components before accepting. The text is formatted for comfortable reading; limitations apply only to the extent permitted by law.",
                "Lesen Sie vor der Zustimmung die Bedingungen, Datenhinweise und Informationen zu Drittkomponenten. Die Einschränkungen gelten nur, soweit dies gesetzlich zulässig ist.",
                "Avant d’accepter, consultez les conditions, les pratiques relatives aux données et les composants tiers. Les limitations ne s’appliquent que dans la mesure autorisée par la loi."),
            _palette.Muted,
            9.3f,
            980);
        description.Margin = Padding.Empty;
        header.Controls.Add(description);
        return header;
    }

    private void LayoutWorkspace()
    {
        if (_workspace.ClientSize.Width <= 0 || _workspace.ClientSize.Height <= 0)
            return;

        var sideGutter = LogicalToDeviceUnits(28);
        var verticalGutter = LogicalToDeviceUnits(24);
        var maximumContentWidth = LogicalToDeviceUnits(1040);
        var availableWidth = Math.Max(LogicalToDeviceUnits(620), _workspace.ClientSize.Width - sideGutter * 2);
        var width = Math.Min(maximumContentWidth, availableWidth);
        var height = Math.Max(LogicalToDeviceUnits(500), _workspace.ClientSize.Height - verticalGutter * 2);
        _layout.Bounds = new Rectangle(
            Math.Max(sideGutter, (_workspace.ClientSize.Width - width) / 2),
            verticalGutter,
            width,
            height);
    }

    private void SelectDocument(int index)
    {
        if (index < 0 || index >= _documents.Length)
            return;

        _selectedDocument = index;
        var document = _documents[index];
        _documentTitle.Text = document.NavigationTitle;
        _documentPosition.Text = L(
            $"Документ {index + 1} из {_documents.Length}",
            $"Document {index + 1} of {_documents.Length}",
            $"Dokument {index + 1} von {_documents.Length}",
            $"Document {index + 1} sur {_documents.Length}");
        _viewer.SetDocument(document.Text);

        for (var buttonIndex = 0; buttonIndex < _navigation.Length; buttonIndex++)
            _navigation[buttonIndex].SetSelected(buttonIndex == index);
    }

    private void CopyCurrentDocument(object? sender, EventArgs eventArgs)
    {
        var text = _documents[_selectedDocument].Text;
        if (string.IsNullOrWhiteSpace(text))
            return;

        Clipboard.SetText(text);
        _copyFeedbackTimer.Stop();
        _copyButton.Text = L("Скопировано", "Copied", "Kopiert", "Copié");
        _copyFeedbackTimer.Start();
    }

    private void HandleNavigationKeys(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.KeyCode is not (Keys.Left or Keys.Right))
            return;

        var offset = eventArgs.KeyCode == Keys.Right ? 1 : -1;
        SelectDocument((_selectedDocument + offset + _documents.Length) % _documents.Length);
        eventArgs.Handled = true;
        eventArgs.SuppressKeyPress = true;
    }

    private DocumentDefinition[] CreateDocuments(string language) =>
    [
        new(
            L("Лицензия и риски", "License and risks", "Lizenz und Risiken", "Licence et risques"),
            L("Условия и безопасное использование", "Terms and safe use", "Bedingungen und sichere Nutzung", "Conditions et utilisation sûre"),
            LegalDocuments.Read("EULA", language)),
        new(
            L("Конфиденциальность", "Privacy", "Datenschutz", "Confidentialité"),
            L("Локальные данные и разрешения", "Local data and permissions", "Lokale Daten und Berechtigungen", "Données locales et autorisations"),
            LegalDocuments.Read("PRIVACY", language)),
        new(
            L("Сторонние компоненты", "Third-party notices", "Drittkomponenten", "Composants tiers"),
            L("Лицензии и товарные знаки", "Licences and trademarks", "Lizenzen und Marken", "Licences et marques"),
            LegalDocuments.Read("THIRD-PARTY-NOTICES", language))
    ];

    private string L(string ru, string en, string de, string fr) =>
        _language switch { "ru" => ru, "de" => de, "fr" => fr, _ => en };

    private static string NormalizeLanguage(string language) => language.ToLowerInvariant() switch
    {
        "ru" => "ru",
        "de" => "de",
        "fr" => "fr",
        _ => "en"
    };

    private sealed record DocumentDefinition(string NavigationTitle, string NavigationCaption, string Text);
}

internal sealed class LegalNavButton : Control
{
    private readonly UiPalette _palette;
    private readonly int _number;
    private readonly string _title;
    private readonly string _caption;
    private bool _selected;
    private bool _hovered;

    public LegalNavButton(UiPalette palette, int number, string title, string caption)
    {
        _palette = palette;
        _number = number;
        _title = title;
        _caption = caption;
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable |
            ControlStyles.UserPaint,
            true);
    }

    public void SetSelected(bool selected)
    {
        if (_selected == selected)
            return;
        _selected = selected;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs eventArgs)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(eventArgs);
    }

    protected override void OnMouseLeave(EventArgs eventArgs)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(eventArgs);
    }

    protected override void OnGotFocus(EventArgs eventArgs)
    {
        Invalidate();
        base.OnGotFocus(eventArgs);
    }

    protected override void OnLostFocus(EventArgs eventArgs)
    {
        Invalidate();
        base.OnLostFocus(eventArgs);
    }

    protected override void OnKeyDown(KeyEventArgs eventArgs)
    {
        if (eventArgs.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            eventArgs.Handled = true;
            eventArgs.SuppressKeyPress = true;
        }
        base.OnKeyDown(eventArgs);
    }

    protected override void OnPaint(PaintEventArgs eventArgs)
    {
        base.OnPaint(eventArgs);
        if (ClientSize.Width < 4 || ClientSize.Height < 4)
            return;

        eventArgs.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var fillColor = _selected
            ? _palette.Accent
            : _hovered ? _palette.SurfaceSoft : _palette.Surface;
        var borderColor = _selected ? _palette.AccentHover : _palette.Border;
        using var path = Ui.RoundedPath(bounds, 12);
        using var fill = new SolidBrush(fillColor);
        using var border = new Pen(borderColor, _selected || Focused ? 1.6f : 1f);
        eventArgs.Graphics.FillPath(fill, path);
        eventArgs.Graphics.DrawPath(border, path);

        var foreground = _selected ? _palette.AccentText : _palette.Text;
        var muted = _selected ? Color.FromArgb(230, _palette.AccentText) : _palette.Muted;
        var badgeBounds = new Rectangle(16, (Height - 30) / 2, 30, 30);
        using var badgeFill = new SolidBrush(_selected ? Color.FromArgb(45, Color.White) : _palette.SurfaceAlt);
        eventArgs.Graphics.FillEllipse(badgeFill, badgeBounds);
        using var numberFont = Ui.Body(8.6f, FontStyle.Bold);
        TextRenderer.DrawText(
            eventArgs.Graphics,
            _number.ToString(),
            numberFont,
            badgeBounds,
            foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textLeft = badgeBounds.Right + 12;
        using var titleFont = Ui.Body(9.3f, FontStyle.Bold);
        using var captionFont = Ui.Body(8.1f);
        TextRenderer.DrawText(
            eventArgs.Graphics,
            _title,
            titleFont,
            new Rectangle(textLeft, 14, Math.Max(0, Width - textLeft - 14), 21),
            foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(
            eventArgs.Graphics,
            _caption,
            captionFont,
            new Rectangle(textLeft, 36, Math.Max(0, Width - textLeft - 14), 18),
            muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }
}

internal sealed class LegalCard : Panel
{
    private readonly UiPalette _palette;

    public LegalCard(UiPalette palette)
    {
        _palette = palette;
        BackColor = palette.Surface;
        DoubleBuffered = true;
        Resize += (_, _) => Shape();
    }

    protected override void OnPaint(PaintEventArgs eventArgs)
    {
        base.OnPaint(eventArgs);
        if (Width < 3 || Height < 3)
            return;

        eventArgs.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Ui.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 14);
        using var border = new Pen(_palette.Border);
        eventArgs.Graphics.DrawPath(border, path);
    }

    private void Shape()
    {
        if (Width < 3 || Height < 3)
            return;

        using var path = Ui.RoundedPath(new Rectangle(0, 0, Width, Height), 14);
        Region?.Dispose();
        Region = new Region(path);
    }
}

internal sealed class LegalDocumentView : RichTextBox
{
    private const int EmSetMargins = 0x00D3;
    private const int EcLeftMargin = 0x0001;
    private const int EcRightMargin = 0x0002;
    private readonly UiPalette _palette;

    public LegalDocumentView(UiPalette palette)
    {
        _palette = palette;
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        BackColor = palette.Surface;
        ForeColor = palette.Text;
        Font = Ui.Body(10.2f);
        DetectUrls = false;
        HideSelection = false;
        ShortcutsEnabled = true;
        WordWrap = true;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        TabStop = true;
    }

    public void SetDocument(string text)
    {
        Rtf = LegalRtfFormatter.Format(text, _palette);
        SelectionStart = 0;
        SelectionLength = 0;
        ScrollToCaret();
    }

    protected override void OnHandleCreated(EventArgs eventArgs)
    {
        base.OnHandleCreated(eventArgs);
        var left = LogicalToDeviceUnits(2);
        var right = LogicalToDeviceUnits(12);
        var margins = (right << 16) | (left & 0xFFFF);
        SendMessage(Handle, EmSetMargins, (nint)(EcLeftMargin | EcRightMargin), (nint)margins);
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern nint SendMessage(nint window, int message, nint parameter, nint data);
}

internal static partial class LegalRtfFormatter
{
    [GeneratedRegex(@"^\d+[.)]\s+", RegexOptions.CultureInvariant)]
    private static partial Regex NumberedHeadingPattern();

    public static string Format(string text, UiPalette palette)
    {
        var result = new StringBuilder(Math.Max(2048, text.Length * 2));
        result.Append(@"{\rtf1\ansi\deff0\viewkind4\uc1");
        result.Append(@"{\fonttbl{\f0 Segoe UI;}{\f1 Bahnschrift;}}");
        AppendColorTable(result, palette.Text, palette.Muted, palette.AccentHover);

        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        var contentIndex = 0;
        foreach (var sourceLine in lines)
        {
            var line = sourceLine.Trim();
            if (line.Length == 0)
                continue;

            if (contentIndex == 0)
            {
                result.Append(@"\pard\keepn\sb0\sa150\sl360\slmult1\f1\fs30\b\cf1 ");
            }
            else if (contentIndex == 1 && IsVersionLine(line))
            {
                result.Append(@"\pard\sb0\sa250\sl240\slmult1\f0\fs18\b0\cf2 ");
            }
            else if (IsHeading(line))
            {
                result.Append(@"\pard\keepn\sb220\sa95\sl286\slmult1\f1\fs23\b\cf3 ");
            }
            else if (line.StartsWith('•'))
            {
                result.Append(@"\pard\li330\fi-190\sb15\sa105\sl282\slmult1\f0\fs21\b0\cf1 ");
            }
            else
            {
                result.Append(@"\pard\sb0\sa170\sl288\slmult1\f0\fs21\b0\cf1 ");
            }

            AppendEscaped(result, line);
            result.Append(@"\par ");
            contentIndex++;
        }

        result.Append('}');
        return result.ToString();
    }

    private static bool IsVersionLine(string line) =>
        line.StartsWith("Версия", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("Version", StringComparison.OrdinalIgnoreCase);

    private static bool IsHeading(string line)
    {
        if (NumberedHeadingPattern().IsMatch(line))
            return true;
        if (line.Length > 80 || line.Any(char.IsLower))
            return false;
        return line.Any(char.IsLetter);
    }

    private static void AppendColorTable(StringBuilder target, Color text, Color muted, Color accent)
    {
        target.Append(@"{\colortbl;");
        AppendColor(target, text);
        AppendColor(target, muted);
        AppendColor(target, accent);
        target.Append('}');
    }

    private static void AppendColor(StringBuilder target, Color color) =>
        target.Append("\\red").Append(color.R)
            .Append("\\green").Append(color.G)
            .Append("\\blue").Append(color.B)
            .Append(';');

    private static void AppendEscaped(StringBuilder target, string text)
    {
        foreach (var character in text)
        {
            switch (character)
            {
                case '\\':
                    target.Append(@"\\");
                    break;
                case '{':
                    target.Append(@"\{");
                    break;
                case '}':
                    target.Append(@"\}");
                    break;
                default:
                    if (character <= 0x7F)
                    {
                        target.Append(character);
                    }
                    else
                    {
                        target.Append("\\u").Append(unchecked((short)character)).Append('?');
                    }
                    break;
            }
        }
    }
}

internal static class LegalDocuments
{
    public static string Read(string kind, string language)
    {
        try
        {
            using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("KAI.Payload.zip");
            if (resource is null)
                return Missing(language);
            using var archive = new ZipArchive(resource, ZipArchiveMode.Read, leaveOpen: false, Encoding.UTF8);
            var entry = FindEntry(archive, kind, language);
            if (entry is null && language != "en")
                entry = FindEntry(archive, kind, "en");
            if (entry is null)
                return Missing(language);
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8, true);
            return reader.ReadToEnd();
        }
        catch (Exception error)
        {
            return Missing(language) + Environment.NewLine + Environment.NewLine + error.Message;
        }
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string kind, string language)
    {
        var expected = "LEGAL/" + kind + "-" + language + ".txt";
        return archive.Entries.FirstOrDefault(item =>
        {
            // Compress-Archive stores Windows paths with backslashes. ZipArchive
            // exposes those separators verbatim, while other ZIP tools use '/'.
            var normalized = item.FullName.Replace('\\', '/').TrimStart('/');
            return normalized.Equals(expected, StringComparison.OrdinalIgnoreCase) ||
                   normalized.EndsWith("/" + expected, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static string Missing(string language) => language switch
    {
        "ru" => "Юридический документ отсутствует во встроенном пакете. Не продолжайте установку.",
        "de" => "Das Rechtsdokument fehlt im eingebetteten Paket. Installation nicht fortsetzen.",
        "fr" => "Le document juridique est absent du paquet intégré. Ne poursuivez pas l’installation.",
        _ => "The legal document is missing from the embedded package. Do not continue installation."
    };
}
