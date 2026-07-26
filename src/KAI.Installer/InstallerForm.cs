using System.ComponentModel;
using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace KAI.Installer;

internal sealed class InstallerForm : Form
{
    private static string Version => typeof(InstallerForm).Assembly.GetName().Version?.ToString(3) ?? "dev";
    private const string TermsVersion = "1.1.0";
    private static readonly UiPalette Theme = UiPalette.Light;
    private readonly Dictionary<Control, string> _localized = new();
    private readonly Dictionary<string, string> _languages = new()
    {
        ["ru"] = "Русский",
        ["en"] = "English",
        ["de"] = "Deutsch",
        ["fr"] = "Français"
    };

    private Panel[] _pages = null!;
    private StepRail _stepRail = null!;
    private Label _pageTitle = null!;
    private Label _pageSubtitle = null!;
    private Label _modeBadge = null!;
    private ComboBox _language = null!;
    private TextBox _destination = null!;
    private TextBox _apoPath = null!;
    private CheckBox _desktopShortcut = null!;
    private CheckBox _launchAfter = null!;
    private CheckBox _openExtensionAfter = null!;
    private CheckBox _acceptLicense = null!;
    private CheckBox _acceptAudioRisk = null!;
    private CheckBox _acceptPrivacy = null!;
    private Label[] _checks = null!;
    private Label _readyTitle = null!;
    private Label _readySummary = null!;
    private Label _installTitle = null!;
    private Label _installSubtitle = null!;
    private KProgressBar _progress = null!;
    private RoundedCard _completionCard = null!;
    private RoundedCard _detailsCard = null!;
    private TextBox _details = null!;
    private KButton _detailsToggle = null!;
    private KButton _back = null!;
    private KButton _cancel = null!;
    private KButton _next = null!;
    private KButton _install = null!;
    private KButton _finish = null!;
    private Panel _pageHost = null!;
    private Control _footer = null!;

    private int _step;
    private bool _installing;
    private bool _installed;
    private bool _canInstall;
    private bool _allowClose;
    private bool _initializing = true;
    private string _currentLanguage = "en";
    private string _installedExtension = string.Empty;
    private string _installedApp = string.Empty;
    private string? _existingVersion;

    public InstallerForm() : this(true)
    {
    }

    internal InstallerForm(bool fitToWorkingArea)
    {
        Text = "KAI 5.1 Setup";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(900, 640);
        Size = new Size(1240, 820);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Ui.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { }

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Background,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 242));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildSidebar(), 0, 0);
        root.Controls.Add(BuildMain(), 1, 0);
        Controls.Add(root);

        _destination.Text = GetDefaultDestination();
        _apoPath.Text = FindApoConfigPath() ?? string.Empty;
        _existingVersion = GetInstalledVersion();
        _currentLanguage = LanguageStore.Read();
        _language.SelectedValue = _currentLanguage;
        _initializing = false;
        ApplyLanguage();
        ShowStep(0);
        FormClosing += OnFormClosing;
        if (fitToWorkingArea) Shown += (_, _) => FitToWorkingArea();
    }

    private void FitToWorkingArea()
    {
        StartPosition = FormStartPosition.Manual;
        Bounds = CalculateInitialBounds(Screen.FromControl(this).WorkingArea, MinimumSize);
    }

    internal static Rectangle CalculateInitialBounds(Rectangle working, Size minimum)
    {
        var preferredWidth = Math.Clamp((int)Math.Round(working.Width * 0.72), 1100, 1380);
        var preferredHeight = Math.Clamp((int)Math.Round(working.Height * 0.88), 700, 900);
        var availableWidth = Math.Max(1, working.Width - Math.Min(32, working.Width - 1));
        var availableHeight = Math.Max(1, working.Height - Math.Min(32, working.Height - 1));
        var width = Math.Clamp(preferredWidth, Math.Min(minimum.Width, availableWidth), availableWidth);
        var height = Math.Clamp(preferredHeight, Math.Min(minimum.Height, availableHeight), availableHeight);
        return new Rectangle(
            working.Left + Math.Max(0, (working.Width - width) / 2),
            working.Top + Math.Max(0, (working.Height - height) / 2),
            width,
            height);
    }
    private Control BuildSidebar()
    {
        var sidebar = new GradientPanel(Theme)
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 26, 18, 22)
        };
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent,
            Margin = Padding.Empty
        };
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var brand = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 28)
        };
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        brand.Controls.Add(new PictureBox
        {
            Image = Icon?.ToBitmap(),
            Size = new Size(48, 48),
            SizeMode = PictureBoxSizeMode.Zoom
        }, 0, 0);
        var brandText = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, BackColor = Color.Transparent };
        brandText.Controls.Add(Ui.Label("KAI 5.1", Theme.Text, 18, FontStyle.Bold, true));
        brandText.Controls.Add(Ui.Label("SETUP  •  " + Version, Theme.Muted, 8.2f, FontStyle.Bold));
        brand.Controls.Add(brandText, 1, 0);
        stack.Controls.Add(brand, 0, 0);

        var stages = L(Ui.Label(string.Empty, Theme.Muted, 8.2f, FontStyle.Bold), "stages");
        stack.Controls.Add(stages, 0, 1);
        _stepRail = new StepRail(Theme) { Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 8) };
        stack.Controls.Add(_stepRail, 0, 2);

        var trust = new RoundedCard(Theme, Theme.SidebarSurface)
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(14),
            Margin = Padding.Empty
        };
        trust.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 9, FontStyle.Bold), "local_title"));
        var trustText = L(Ui.Wrap(string.Empty, Theme.Muted, 8.3f, 180), "local_text");
        trust.Controls.Add(trustText);
        stack.Controls.Add(trust, 0, 3);
        sidebar.Controls.Add(stack);
        return sidebar;
    }

    private Control BuildMain()
    {
        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Background,
            Padding = new Padding(32, 24, 32, 18)
        };
        main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        main.Controls.Add(BuildHeader(), 0, 0);

        _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background, Margin = new Padding(0, 16, 0, 12) };
        _pages = new[] { BuildWelcomePage(), BuildOptionsPage(), BuildChecksPage(), BuildInstallPage() };
        foreach (var page in _pages) _pageHost.Controls.Add(page);
        main.Controls.Add(_pageHost, 0, 1);
        _footer = BuildFooter();
        main.Controls.Add(_footer, 0, 2);
        return main;
    }

    private Control BuildHeader()
    {
        var header = new TableLayoutPanel
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = Theme.Background,
            MinimumSize = new Size(0, 68),
            Height = 68
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var text = new TableLayoutPanel
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            RowCount = 2,
            BackColor = Theme.Background,
            Margin = Padding.Empty
        };
        text.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        text.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _pageTitle = Ui.Label(string.Empty, Theme.Text, 20, FontStyle.Bold, true);
        _pageSubtitle = Ui.Wrap(string.Empty, Theme.Muted, 9.2f, 610);
        _pageTitle.AutoEllipsis = true;
        _pageTitle.MaximumSize = new Size(0, 36);
        _pageSubtitle.AutoSize = false;
        _pageSubtitle.Dock = DockStyle.Fill;
        _pageSubtitle.AutoEllipsis = true;
        text.Controls.Add(_pageTitle);
        text.Controls.Add(_pageSubtitle);
        header.Controls.Add(text, 0, 0);

        var tools = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Background
        };
        _modeBadge = Ui.Pill(string.Empty, Theme.SurfaceAlt, Theme.AccentHover);
        tools.Controls.Add(_modeBadge);
        _language = new ComboBox
        {
            Width = 108,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            FlatStyle = FlatStyle.Flat,
            Font = Ui.Body(8.8f),
            DisplayMember = "Value",
            ValueMember = "Key",
            DataSource = _languages.ToList()
        };
        _language.SelectedValueChanged += (_, _) =>
        {
            if (_initializing) return;
            if (_language.SelectedValue is string value && _languages.ContainsKey(value))
            {
                _currentLanguage = value;
                LanguageStore.Write(value);
                ApplyLanguage();
            }
        };
        tools.Controls.Add(_language);
        header.Controls.Add(tools, 1, 0);
        return header;
    }

    private Panel BuildWelcomePage()
    {
        var page = NewPage(out var stack);
        var hero = Card();
        hero.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 13.5f, FontStyle.Bold, true), "hero_title"));
        hero.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Muted, 9.3f, 670), "hero_text"));
        var pills = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, BackColor = Theme.Surface, Margin = new Padding(0, 12, 0, 0) };
        pills.Controls.Add(Ui.Pill("KAI SPATIAL", Theme.SurfaceAlt, Theme.AccentHover));
        pills.Controls.Add(Ui.Pill("NATIVE 5.1", Theme.SurfaceAlt, Theme.Success));
        pills.Controls.Add(L(Ui.Pill(string.Empty, Theme.SurfaceAlt, Theme.Text), "offline"));
        hero.Controls.Add(pills);
        stack.Controls.Add(hero);

        var contents = Card();
        contents.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 11, FontStyle.Bold), "included"));
        contents.Controls.Add(Feature("01", "desktop_title", "desktop_text"));
        contents.Controls.Add(Feature("02", "extension_title", "extension_text"));
        contents.Controls.Add(Feature("03", "apo_title", "apo_text"));
        stack.Controls.Add(contents);

        var note = Card(Theme.Notice);
        note.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 10, FontStyle.Bold), "before_title"));
        note.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Text, 8.9f, 670), "before_text"));
        stack.Controls.Add(note);
        return page;
    }

    private Control Feature(string number, string titleKey, string textKey)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            ColumnCount = 2,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 12, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.Controls.Add(Ui.Pill(number, Theme.SurfaceAlt, Theme.AccentHover), 0, 0);
        var text = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, BackColor = Theme.Surface };
        text.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 9.3f, FontStyle.Bold), titleKey));
        text.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Muted, 8.6f, 610), textKey));
        row.Controls.Add(text, 1, 0);
        return row;
    }

    private Panel BuildOptionsPage()
    {
        var page = NewPage(out var stack);
        var destination = Card();
        destination.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 11, FontStyle.Bold), "destination_title"));
        destination.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Muted, 8.7f, 670), "destination_text"));
        var destinationRow = InputRow(out _destination, out var browseDestination, "browse");
        browseDestination.Click += (_, _) => BrowseFolder(_destination, T("destination_dialog"));
        destination.Controls.Add(destinationRow);
        stack.Controls.Add(destination);

        var components = Card();
        components.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 11, FontStyle.Bold), "components"));
        components.Controls.Add(Component("component_core"));
        components.Controls.Add(Component("component_extension"));
        components.Controls.Add(Component("component_apo"));
        stack.Controls.Add(components);

        var options = Card();
        options.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 11, FontStyle.Bold), "after_title"));
        _desktopShortcut = L(Ui.Check(string.Empty, true), "desktop_shortcut");
        _launchAfter = L(Ui.Check(string.Empty, true), "launch_after");
        _openExtensionAfter = L(Ui.Check(string.Empty, true), "open_extension_after");
        options.Controls.Add(_desktopShortcut);
        options.Controls.Add(_launchAfter);
        options.Controls.Add(_openExtensionAfter);
        stack.Controls.Add(options);

        var apo = Card(Theme.SurfaceSoft);
        apo.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 10.5f, FontStyle.Bold), "apo_path_title"));
        apo.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Muted, 8.6f, 670), "apo_path_text"));
        var apoRow = InputRow(out _apoPath, out var browseApo, "choose");
        browseApo.Click += (_, _) => BrowseFolder(_apoPath, T("apo_dialog"));
        apo.Controls.Add(apoRow);
        stack.Controls.Add(apo);

        var legal = Card(Theme.Notice);
        legal.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 10.5f, FontStyle.Bold), "legal_title"));
        legal.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Text, 8.7f, 670), "legal_warning"));
        var openLegal = L(Ui.Button(string.Empty, false, Theme), "legal_open");
        openLegal.Click += (_, _) => new LegalDialog(_currentLanguage).ShowDialog(this);
        legal.Controls.Add(openLegal);
        _acceptLicense = L(Ui.Check(string.Empty, false), "accept_license");
        _acceptAudioRisk = L(Ui.Check(string.Empty, false), "accept_audio_risk");
        _acceptPrivacy = L(Ui.Check(string.Empty, false), "accept_privacy");
        foreach (var consent in new[] { _acceptLicense, _acceptAudioRisk, _acceptPrivacy })
        {
            consent.MaximumSize = new Size(670, 0);
            consent.CheckedChanged += (_, _) => { if (_step == 2) RunPreflight(); };
            legal.Controls.Add(consent);
        }
        stack.Controls.Add(legal);
        return page;
    }

    private Control Component(string key)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            ColumnCount = 3,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 11, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Controls.Add(Ui.Label("✓", Theme.Success, 10.5f, FontStyle.Bold), 0, 0);
        row.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 9, FontStyle.Bold), key), 1, 0);
        row.Controls.Add(L(Ui.Pill(string.Empty, Theme.SurfaceAlt, Theme.Muted), "required"), 2, 0);
        return row;
    }

    private Control InputRow(out TextBox input, out KButton button, string buttonKey)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            ColumnCount = 2,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 11, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        input = Ui.Input();
        button = L(Ui.Button(string.Empty, false, Theme), buttonKey);
        row.Controls.Add(input, 0, 0);
        row.Controls.Add(button, 1, 0);
        return row;
    }

    private Panel BuildChecksPage()
    {
        var page = NewPage(out var stack);
        var checks = Card();
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, BackColor = Theme.Surface };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 11, FontStyle.Bold), "checks_title"), 0, 0);
        var recheck = L(Ui.Button(string.Empty, false, Theme), "recheck");
        recheck.Click += (_, _) => RunPreflight();
        header.Controls.Add(recheck, 1, 0);
        checks.Controls.Add(header);
        _checks = new[]
        {
            CheckLabel(), CheckLabel(), CheckLabel(), CheckLabel(), CheckLabel(), CheckLabel(), CheckLabel()
        };
        foreach (var label in _checks) checks.Controls.Add(label);
        stack.Controls.Add(checks);

        var ready = Card(Theme.SurfaceSoft);
        _readyTitle = Ui.Label(string.Empty, Theme.Muted, 11, FontStyle.Bold);
        _readySummary = Ui.Wrap(string.Empty, Theme.Muted, 8.8f, 670);
        ready.Controls.Add(_readyTitle);
        ready.Controls.Add(_readySummary);
        stack.Controls.Add(ready);
        return page;
    }

    private static Label CheckLabel() => new()
    {
        AutoSize = true,
        Dock = DockStyle.Top,
        ForeColor = Theme.Muted,
        Font = Ui.Body(9f, FontStyle.Bold),
        Margin = new Padding(0, 11, 0, 0)
    };

    private Panel BuildInstallPage()
    {
        var page = NewPage(out var stack);
        var progressCard = Card();
        _installTitle = Ui.Label(string.Empty, Theme.Text, 13.5f, FontStyle.Bold, true);
        _installSubtitle = Ui.Wrap(string.Empty, Theme.Muted, 9, 670);
        _progress = new KProgressBar(Theme) { Dock = DockStyle.Top, Height = 12, Margin = new Padding(0, 16, 0, 6) };
        progressCard.Controls.Add(_installTitle);
        progressCard.Controls.Add(_installSubtitle);
        progressCard.Controls.Add(_progress);
        stack.Controls.Add(progressCard);

        _completionCard = Card(Theme.Notice);
        _completionCard.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 10.5f, FontStyle.Bold), "connect_title"));
        _completionCard.Controls.Add(L(Ui.Wrap(string.Empty, Theme.Text, 8.8f, 670), "connect_text"));
        var completionActions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, BackColor = Theme.Notice, Margin = new Padding(0, 11, 0, 0) };
        var openChrome = L(Ui.Button(string.Empty, true, Theme), "open_chrome");
        var openExtension = L(Ui.Button(string.Empty, false, Theme), "extension_folder");
        var copyPath = L(Ui.Button(string.Empty, false, Theme), "copy_path");
        openChrome.Click += (_, _) => OpenChromeExtensions();
        openExtension.Click += (_, _) => OpenExtensionFolder();
        copyPath.Click += (_, _) => CopyExtensionPath();
        completionActions.Controls.Add(openChrome);
        completionActions.Controls.Add(openExtension);
        completionActions.Controls.Add(copyPath);
        _completionCard.Controls.Add(completionActions);
        _completionCard.Visible = false;
        stack.Controls.Add(_completionCard);

        _detailsCard = Card(Theme.SurfaceSoft);
        var detailsHeader = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, BackColor = Theme.SurfaceSoft };
        detailsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        detailsHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        detailsHeader.Controls.Add(L(Ui.Label(string.Empty, Theme.Text, 9.5f, FontStyle.Bold), "report_title"), 0, 0);
        _detailsToggle = L(Ui.Button(string.Empty, false, Theme), "show_details");
        _detailsToggle.Click += (_, _) => ToggleDetails();
        detailsHeader.Controls.Add(_detailsToggle, 1, 0);
        _detailsCard.Controls.Add(detailsHeader);
        _details = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 170,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Theme.LogSurface,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Cascadia Mono", 8.3f),
            Visible = false,
            Margin = new Padding(0, 10, 0, 0)
        };
        _detailsCard.Controls.Add(_details);
        var reportActions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, BackColor = Theme.SurfaceSoft, Margin = new Padding(0, 9, 0, 0) };
        var copyReport = L(Ui.Button(string.Empty, false, Theme), "copy_report");
        var openLog = L(Ui.Button(string.Empty, false, Theme), "open_log");
        copyReport.Click += (_, _) => { if (_details.TextLength > 0) Clipboard.SetText(_details.Text); };
        openLog.Click += (_, _) => OpenLog();
        reportActions.Controls.Add(copyReport);
        reportActions.Controls.Add(openLog);
        _detailsCard.Controls.Add(reportActions);
        stack.Controls.Add(_detailsCard);
        return page;
    }

    private Control BuildFooter()
    {
        var footer = new TableLayoutPanel
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Background,
            Padding = new Padding(0, 10, 0, 0),
            Margin = Padding.Empty,
            MinimumSize = new Size(0, 54),
            Height = 54
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var trust = L(Ui.Label(string.Empty, Theme.Muted, 8.1f), "footer");
        trust.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        footer.Controls.Add(trust, 0, 0);
        var actions = new FlowLayoutPanel
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            MinimumSize = new Size(0, 44),
            Height = 44
        };
        _back = L(Ui.Button(string.Empty, false, Theme), "back");
        _cancel = L(Ui.Button(string.Empty, false, Theme), "cancel");
        _next = L(Ui.Button(string.Empty, true, Theme), "next");
        _install = Ui.Button(string.Empty, true, Theme);
        _finish = L(Ui.Button(string.Empty, true, Theme), "finish");
        _back.Click += (_, _) => { if (!_installing) ShowStep(Math.Max(0, _step - 1)); };
        _cancel.Click += (_, _) => Close();
        _next.Click += (_, _) => NextStep();
        _install.Click += InstallClick;
        _finish.Click += (_, _) => Finish();
        // The primary action owns the fully visible right edge at every step.
        actions.Controls.Add(_next);
        actions.Controls.Add(_install);
        actions.Controls.Add(_finish);
        actions.Controls.Add(_cancel);
        actions.Controls.Add(_back);
        footer.Controls.Add(actions, 1, 0);
        return footer;
    }

    internal void ShowStepForLayoutTest(int step, bool installed = false)
    {
        _installed = installed;
        ShowStep(step, false);
    }

    internal Control FooterForLayoutTest => _footer;
    internal Control PageHostForLayoutTest => _pageHost;
    internal IReadOnlyList<Control> NavigationForLayoutTest => new Control[] { _back, _cancel, _next, _install, _finish };

    private static Panel NewPage(out TableLayoutPanel stack)
    {
        var page = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Background, Visible = false };
        stack = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            ColumnCount = 1,
            BackColor = Theme.Background,
            Padding = new Padding(0, 0, 7, 5)
        };
        page.Controls.Add(stack);
        return page;
    }

    private static RoundedCard Card(Color? background = null) => new(Theme, background ?? Theme.Surface)
    {
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Dock = DockStyle.Top,
        ColumnCount = 1,
        Padding = new Padding(19),
        Margin = new Padding(0, 0, 0, 12)
    };

    private T L<T>(T control, string key) where T : Control
    {
        _localized[control] = key;
        return control;
    }

    private string T(string key) => InstallerText.Get(_currentLanguage, key);

    private void ApplyLanguage()
    {
        foreach (var item in _localized) item.Key.Text = T(item.Value);
        _stepRail.Titles = new[] { T("step_welcome"), T("step_options"), T("step_check"), T("step_install") };
        _modeBadge.Text = _existingVersion is null ? T("clean_install") : T("existing") + " " + _existingVersion;
        _install.Text = _existingVersion is null ? T("install") : _existingVersion == Version ? T("repair") : T("update");
        Text = "KAI 5.1 — " + T("setup");
        if (_details.Visible) _detailsToggle.Text = T("hide_details");
        SetHeader();
        if (_step == 2) RunPreflight();
        if (_step == 3 && !_installing && !_installed)
        {
            _installTitle.Text = T("install_initial_title");
            _installSubtitle.Text = T("install_initial_text");
        }
    }

    private void SetHeader()
    {
        var titleKeys = new[] { "step_welcome", "step_options", "step_check", "step_install" };
        var subtitleKeys = new[] { "welcome_subtitle", "options_subtitle", "check_subtitle", "install_subtitle" };
        _pageTitle.Text = T(titleKeys[_step]);
        _pageSubtitle.Text = T(subtitleKeys[_step]);
    }

    private void ShowStep(int step, bool runPreflight = true)
    {
        _step = Math.Clamp(step, 0, 3);
        for (var index = 0; index < _pages.Length; index++)
        {
            _pages[index].Visible = index == _step;
            if (index == _step) _pages[index].BringToFront();
        }
        _stepRail.CurrentStep = _step;
        _back.Visible = _step is 1 or 2;
        _next.Visible = _step < 2;
        _install.Visible = _step == 2;
        _install.Enabled = _canInstall;
        _finish.Visible = _step == 3 && _installed;
        _cancel.Visible = !_installed;
        SetHeader();
        if (_step == 2 && runPreflight) RunPreflight();
        if (_step == 3 && !_installing && !_installed)
        {
            _installTitle.Text = T("install_initial_title");
            _installSubtitle.Text = T("install_initial_text");
        }
        AcceptButton = _step switch
        {
            0 or 1 => _next,
            2 => _install,
            3 when _installed => _finish,
            _ => null
        };
    }

    private void NextStep()
    {
        if (_step == 0) { ShowStep(1); return; }
        try
        {
            _destination.Text = ValidateDestination(_destination.Text);
            ShowStep(2);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, T("destination_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RunPreflight()
    {
        var x64 = Environment.Is64BitOperatingSystem;
        var admin = IsAdministrator();
        var payload = PayloadLength();
        var payloadOk = payload > 0;
        var apoPath = _apoPath.Text.Trim();
        if (apoPath.Length == 0)
        {
            apoPath = FindApoConfigPath() ?? string.Empty;
            _apoPath.Text = apoPath;
        }
        var apoOk = Directory.Exists(apoPath) && CanWrite(apoPath);
        var diskOk = CheckDisk(_destination.Text, payload);
        var chromeOk = FindChrome() is not null;
        var legalOk = _acceptLicense.Checked && _acceptAudioRisk.Checked && _acceptPrivacy.Checked;

        SetCheck(_checks[0], x64, T("check_windows_ok"), T("check_windows_bad"));
        SetCheck(_checks[1], admin, T("check_admin_ok"), T("check_admin_bad"));
        SetCheck(_checks[2], apoOk, T("check_apo_ok") + " " + apoPath, T("check_apo_bad"));
        SetCheck(_checks[3], diskOk, T("check_disk_ok"), T("check_disk_bad"));
        SetCheck(_checks[4], payloadOk, T("check_payload_ok") + " " + FormatSize(payload), T("check_payload_bad"));
        SetCheck(_checks[5], chromeOk, T("check_chrome_ok"), T("check_chrome_bad"), true);
        SetCheck(_checks[6], legalOk, T("check_legal_ok"), T("check_legal_bad"));
        _canInstall = x64 && admin && apoOk && diskOk && payloadOk && legalOk;
        _install.Enabled = _canInstall;
        _readyTitle.Text = _canInstall ? T("ready") : T("not_ready");
        _readyTitle.ForeColor = _canInstall ? Theme.Success : Theme.Danger;
        _readySummary.Text = _canInstall
            ? T("ready_text") + Environment.NewLine + _destination.Text
            : T("not_ready_text");
    }

    private static void SetCheck(Label label, bool ok, string success, string failure, bool optional = false)
    {
        label.Text = (ok ? "●  " : optional ? "◐  " : "●  ") + (ok ? success : failure);
        label.ForeColor = ok ? Theme.Success : optional ? Theme.Warning : Theme.Danger;
    }

    private async void InstallClick(object? sender, EventArgs e)
    {
        RunPreflight();
        if (!_canInstall) return;
        _installing = true;
        _installed = false;
        SetControls(false);
        ShowStep(3);
        _details.Clear();
        _completionCard.Visible = false;
        SetProgress(2, T("phase_prepare"), T("phase_prepare_text"));
        var tempRoot = Path.Combine(Path.GetTempPath(), "KAI-5.1-Setup", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempRoot);
            var zip = Path.Combine(tempRoot, "payload.zip");
            await ExtractPayload(zip);
            SetProgress(12, T("phase_extract"), T("phase_extract_text"));
            var extractRoot = Path.Combine(tempRoot, "package");
            ZipFile.ExtractToDirectory(zip, extractRoot);
            var packageRoot = Directory.GetDirectories(extractRoot, "KAI-5.1-*-win-x64").SingleOrDefault()
                ?? throw new InvalidDataException(T("error_payload_root"));
            SetProgress(22, T("phase_verify"), T("phase_verify_text"));
            var verified = await Task.Run(() => VerifyChecksums(packageRoot));
            Append("SHA-256: " + verified);
            SetupLog.Write($"Legal acceptance: version={Version}; language={_currentLanguage}; license=true; audioRisk=true; privacy=true; utc={DateTime.UtcNow:O}");

            var result = await RunScript(
                Path.Combine(packageRoot, "scripts", "install.ps1"),
                ValidateDestination(_destination.Text),
                _apoPath.Text.Trim(),
                _desktopShortcut.Checked);
            if (result.ExitCode != 0)
            {
                var reason = result.Error.Trim();
                if (reason.Length == 0) reason = "PowerShell exit code " + result.ExitCode;
                throw new InvalidOperationException(reason);
            }
            _installedExtension = Path.Combine(_destination.Text, "extension");
            _installedApp = Path.Combine(_destination.Text, "app", "SurroundStudio.App.exe");
            _installed = true;
            _installing = false;
            SetProgress(100, T("done_title"), T("done_text"));
            _completionCard.Visible = true;
            _finish.Visible = true;
            _cancel.Visible = false;
            AcceptButton = _finish;
            SetupLog.Write("Setup completed: " + _destination.Text);
        }
        catch (Exception error)
        {
            _installing = false;
            _progress.Error = true;
            _progress.Value = 0;
            _installTitle.Text = T("failed_title");
            _installTitle.ForeColor = Theme.Danger;
            _installSubtitle.Text = T("failed_text");
            Append("ERROR: " + error.Message);
            SetupLog.Write("Setup failed: " + error);
            _details.Visible = true;
            _detailsToggle.Text = T("hide_details");
            _back.Visible = true;
            _back.Enabled = true;
            _cancel.Visible = true;
            _cancel.Enabled = true;
            MessageBox.Show(this, T("failed_dialog") + Environment.NewLine + error.Message, "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetControls(true);
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); }
            catch { }
        }
    }

    private async Task<ScriptResult> RunScript(string script, string destination, string apo, bool desktopShortcut)
    {
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            WorkingDirectory = Path.GetDirectoryName(script)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
            CreateNoWindow = true
        };
        foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-DestinationRoot", destination, "-ApoConfigPath", apo, "-AcceptedLicenseVersion", TermsVersion })
            start.ArgumentList.Add(argument);
        if (desktopShortcut) start.ArgumentList.Add("-CreateDesktopShortcut");
        using var process = Process.Start(start) ?? throw new InvalidOperationException(T("error_powershell"));
        var errorTask = process.StandardError.ReadToEndAsync();
        string? line;
        while ((line = await process.StandardOutput.ReadLineAsync()) is not null)
        {
            var match = Regex.Match(line, "^KAI_PROGRESS\\|(\\d{1,3})\\|([A-Z]+)\\|");
            if (match.Success)
            {
                var percent = 30 + int.Parse(match.Groups[1].Value) * 70 / 100;
                var code = match.Groups[2].Value.ToLowerInvariant();
                SetProgress(percent, T("phase_" + code), T("phase_working"));
            }
            else if (line.Length > 0) Append(line);
        }
        await process.WaitForExitAsync();
        return new ScriptResult(process.ExitCode, await errorTask);
    }

    private void SetProgress(int value, string title, string subtitle)
    {
        _progress.Error = false;
        _progress.Value = Math.Clamp(value, 0, 100);
        _installTitle.ForeColor = value >= 100 ? Theme.Success : Theme.Text;
        _installTitle.Text = title;
        _installSubtitle.Text = subtitle;
        Append($"[{Math.Clamp(value, 0, 100),3}%] {title}");
    }

    private void SetControls(bool enabled)
    {
        _destination.Enabled = enabled;
        _apoPath.Enabled = enabled;
        _desktopShortcut.Enabled = enabled;
        _launchAfter.Enabled = enabled;
        _openExtensionAfter.Enabled = enabled;
        _acceptLicense.Enabled = enabled;
        _acceptAudioRisk.Enabled = enabled;
        _acceptPrivacy.Enabled = enabled;
        _language.Enabled = enabled;
        _cancel.Enabled = enabled && !_installed;
    }

    private void ToggleDetails()
    {
        _details.Visible = !_details.Visible;
        _detailsToggle.Text = _details.Visible ? T("hide_details") : T("show_details");
    }

    private void Finish()
    {
        try
        {
            if (_launchAfter.Checked && File.Exists(_installedApp))
                Process.Start(new ProcessStartInfo(_installedApp) { WorkingDirectory = Path.GetDirectoryName(_installedApp)!, UseShellExecute = true });
            if (_openExtensionAfter.Checked) OpenExtensionFolder();
        }
        catch (Exception error) { MessageBox.Show(this, error.Message, "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        _allowClose = true;
        Close();
    }

    private void BrowseFolder(TextBox target, string description)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = description,
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(target.Text) ? target.Text : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            ShowNewFolderButton = true
        };
        if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.SelectedPath;
    }

    private void OpenExtensionFolder()
    {
        if (!Directory.Exists(_installedExtension))
        {
            MessageBox.Show(this, T("extension_missing"), "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _installedExtension + "\"") { UseShellExecute = true });
    }

    private void OpenChromeExtensions()
    {
        var chrome = FindChrome();
        if (chrome is null)
        {
            MessageBox.Show(this, T("chrome_missing"), "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Process.Start(CreateChromeExtensionsStartInfo(chrome));
    }

    internal static ProcessStartInfo CreateChromeExtensionsStartInfo(string chromePath)
    {
        // Use CreateProcess and ArgumentList so Windows Shell cannot reinterpret
        // or discard Chrome's internal URL when an existing Chrome instance is used.
        var start = new ProcessStartInfo
        {
            FileName = chromePath,
            UseShellExecute = false
        };
        start.ArgumentList.Add("--new-tab");
        start.ArgumentList.Add("chrome://extensions/");
        return start;
    }

    private void CopyExtensionPath()
    {
        if (_installedExtension.Length > 0) Clipboard.SetText(_installedExtension);
    }

    private void OpenLog()
    {
        var path = SetupLog.Path;
        if (File.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
        else MessageBox.Show(this, T("log_missing"), "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Append(string text)
    {
        if (_details.TextLength > 0) _details.AppendText(Environment.NewLine);
        _details.AppendText(text);
        _details.SelectionStart = _details.TextLength;
        _details.ScrollToCaret();
        if (text.Length > 0) SetupLog.Write(text);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_allowClose) return;
        if (_installing)
        {
            e.Cancel = true;
            MessageBox.Show(this, T("wait_close"), "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static string ValidateDestination(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException(InstallerText.Get(LanguageStore.Read(), "destination_empty"));
        var full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(value.Trim())).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var drive = Path.GetPathRoot(full)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(drive) || full.Equals(drive, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(InstallerText.Get(LanguageStore.Read(), "destination_root"));
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (SameOrChild(full, windows)) throw new ArgumentException(InstallerText.Get(LanguageStore.Read(), "destination_windows"));
        foreach (var broad in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        })
        {
            if (full.Equals(Path.GetFullPath(broad).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(InstallerText.Get(LanguageStore.Read(), "destination_shared"));
        }
        return full;
    }

    private static bool SameOrChild(string path, string root)
    {
        var child = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
        var parent = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        return child.Equals(parent, StringComparison.OrdinalIgnoreCase) || child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool CanWrite(string path)
    {
        var probe = Path.Combine(path, ".kai-setup-" + Guid.NewGuid().ToString("N") + ".tmp");
        try { File.WriteAllText(probe, "KAI"); return true; }
        catch { return false; }
        finally { try { if (File.Exists(probe)) File.Delete(probe); } catch { } }
    }

    private static bool CheckDisk(string destination, long payload)
    {
        try
        {
            var required = Math.Max(500L * 1024 * 1024, payload * 4);
            var destinationDrive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(destination))!);
            var tempDrive = new DriveInfo(Path.GetPathRoot(Path.GetTempPath())!);
            return destinationDrive.AvailableFreeSpace > required && tempDrive.AvailableFreeSpace > required;
        }
        catch { return false; }
    }

    private static long PayloadLength()
    {
        try { using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KAI.Payload.zip"); return stream?.Length ?? 0; }
        catch { return 0; }
    }

    private static async Task ExtractPayload(string target)
    {
        await using var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("KAI.Payload.zip")
            ?? throw new InvalidOperationException("Embedded payload is missing.");
        await using var destination = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, true);
        await source.CopyToAsync(destination);
    }

    private static int VerifyChecksums(string packageRoot)
    {
        var manifest = Path.Combine(packageRoot, "checksums.sha256");
        if (!File.Exists(manifest)) throw new InvalidDataException("checksums.sha256 is missing.");
        var safeRoot = Path.GetFullPath(packageRoot) + Path.DirectorySeparatorChar;
        var count = 0;
        foreach (var line in File.ReadLines(manifest, Encoding.UTF8))
        {
            var match = Regex.Match(line, "^([0-9a-f]{64})  (.+)$");
            if (!match.Success) throw new InvalidDataException("Invalid checksum manifest.");
            var relative = match.Groups[2].Value.Replace('/', Path.DirectorySeparatorChar);
            var file = Path.GetFullPath(Path.Combine(packageRoot, relative));
            if (!file.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                throw new InvalidDataException("Unsafe or missing package file: " + relative);
            using var stream = File.OpenRead(file);
            using var sha = SHA256.Create();
            var hash = Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
            if (!hash.Equals(match.Groups[1].Value, StringComparison.Ordinal)) throw new InvalidDataException("SHA-256 mismatch: " + relative);
            count++;
        }
        return count;
    }

    private static string? FindApoConfigPath()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var key = baseKey.OpenSubKey(@"SOFTWARE\EqualizerAPO");
                if (key?.GetValue("ConfigPath") is string value && Directory.Exists(value)) return value;
            }
            catch { }
        }
        return null;
    }

    private static string? GetInstalledVersion()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\KAI\KAI 5.1");
            return key?.GetValue("Version") as string;
        }
        catch { return null; }
    }

    private static string GetDefaultDestination()
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(@"SOFTWARE\KAI\KAI 5.1");
            if (key?.GetValue("DestinationRoot") is string value && value.Length > 0) return value;
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KAI 5.1");
    }

    private static string? FindChrome()
    {
        var candidates = new List<string>();
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                    using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe");
                    if (key?.GetValue(null) is string registered && registered.Length > 0)
                        candidates.Add(registered.Trim('"'));
                }
                catch { }
            }
        }
        candidates.AddRange(new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe")
        });
        return candidates.FirstOrDefault(File.Exists);
    }

    private static string FormatSize(long bytes) => bytes <= 0 ? "0 MB" : (bytes / 1024d / 1024d).ToString("0.0") + " MB";
    private sealed record ScriptResult(int ExitCode, string Error);
}

internal static class InstallerText
{
    private static readonly Dictionary<string, string[]> Texts = new()
    {
        ["stages"] = A("ЭТАПЫ УСТАНОВКИ", "INSTALLATION STEPS", "INSTALLATIONSSCHRITTE", "ÉTAPES D’INSTALLATION"),
        ["local_title"] = A("Локально и безопасно", "Local and safe", "Lokal und sicher", "Local et sécurisé"),
        ["local_text"] = A("Звук не отправляется в облако. Setup меняет только KAI, Native Messaging и Equalizer APO.", "Audio never goes to the cloud. Setup changes only KAI, Native Messaging and Equalizer APO.", "Audio wird nie in die Cloud gesendet. Setup ändert nur KAI, Native Messaging und Equalizer APO.", "Le son n’est jamais envoyé dans le cloud. Setup ne modifie que KAI, Native Messaging et Equalizer APO."),
        ["step_welcome"] = A("Добро пожаловать", "Welcome", "Willkommen", "Bienvenue"),
        ["step_options"] = A("Параметры", "Options", "Optionen", "Options"),
        ["step_check"] = A("Проверка", "System check", "Systemprüfung", "Vérification"),
        ["step_install"] = A("Установка", "Installation", "Installation", "Installation"),
        ["welcome_subtitle"] = A("Один мастер устанавливает программу, расширение и безопасную связь с Equalizer APO.", "One wizard installs the app, extension and safe Equalizer APO integration.", "Ein Assistent installiert App, Erweiterung und die sichere Equalizer-APO-Anbindung.", "Un seul assistant installe l’application, l’extension et l’intégration sécurisée à Equalizer APO."),
        ["options_subtitle"] = A("Выберите каталог и только те действия, которые действительно нужны.", "Choose the destination and only the actions you actually need.", "Wählen Sie Zielordner und nur die wirklich benötigten Aktionen.", "Choisissez le dossier et uniquement les actions réellement utiles."),
        ["check_subtitle"] = A("Setup ничего не изменит, пока обязательные проверки не пройдут.", "Setup changes nothing until every required check passes.", "Setup ändert nichts, bevor alle Pflichtprüfungen bestanden sind.", "Setup ne modifie rien tant que les vérifications requises ne sont pas validées."),
        ["install_subtitle"] = A("Целостность, прогресс, откат и понятный технический отчёт.", "Integrity, live progress, rollback and a clear technical report.", "Integrität, Live-Fortschritt, Rollback und ein verständlicher Bericht.", "Intégrité, progression en direct, restauration et rapport technique clair."),
        ["clean_install"] = A("ЧИСТАЯ УСТАНОВКА", "CLEAN INSTALL", "NEUINSTALLATION", "NOUVELLE INSTALLATION"),
        ["existing"] = A("НАЙДЕНА", "FOUND", "GEFUNDEN", "TROUVÉE"),
        ["setup"] = A("установка", "setup", "Setup", "installation"),
        ["hero_title"] = A("Полный контур KAI 5.1", "The complete KAI 5.1 chain", "Die vollständige KAI-5.1-Kette", "La chaîne KAI 5.1 complète"),
        ["hero_text"] = A("Программа управляет матрицей стерео → 5.1, расширение отслеживает воспроизведение, а Equalizer APO применяет DSP к выбранному выходу Windows.", "The app controls the stereo → 5.1 matrix, the extension tracks playback and Equalizer APO applies DSP to the selected Windows output.", "Die App steuert die Stereo-→-5.1-Matrix, die Erweiterung erkennt die Wiedergabe und Equalizer APO verarbeitet den gewählten Windows-Ausgang.", "L’application contrôle la matrice stéréo → 5.1, l’extension détecte la lecture et Equalizer APO traite la sortie Windows choisie."),
        ["offline"] = A("БЕЗ ОБЛАКА", "NO CLOUD", "OHNE CLOUD", "SANS CLOUD"),
        ["included"] = A("Что будет установлено", "What will be installed", "Installierte Komponenten", "Composants installés"),
        ["desktop_title"] = A("KAI 5.1 Desktop", "KAI 5.1 Desktop", "KAI 5.1 Desktop", "KAI 5.1 Desktop"),
        ["desktop_text"] = A("Пресеты, уровни, задержки, REW, диагностика и журнал ошибок.", "Presets, levels, delays, REW, diagnostics and error logs.", "Presets, Pegel, Verzögerungen, REW, Diagnose und Fehlerprotokolle.", "Préréglages, niveaux, délais, REW, diagnostic et journaux d’erreurs."),
        ["extension_title"] = A("Расширение Chrome", "Chrome extension", "Chrome-Erweiterung", "Extension Chrome"),
        ["extension_text"] = A("Сообщает о вкладке и воспроизведении без захвата аудиопотока.", "Reports the active tab and playback without capturing the audio stream.", "Meldet Tab und Wiedergabe, ohne den Audiostream abzugreifen.", "Signale l’onglet et la lecture sans capturer le flux audio."),
        ["apo_title"] = A("Безопасная APO-интеграция", "Safe APO integration", "Sichere APO-Integration", "Intégration APO sécurisée"),
        ["apo_text"] = A("Include, Native Messaging, резервная копия, откат и удаление через Windows.", "Include, Native Messaging, backup, rollback and Windows uninstall.", "Include, Native Messaging, Sicherung, Rollback und Windows-Deinstallation.", "Include, Native Messaging, sauvegarde, restauration et désinstallation Windows."),
        ["before_title"] = A("Перед началом", "Before you start", "Vor dem Start", "Avant de commencer"),
        ["before_text"] = A("Equalizer APO должен быть установлен и подключён к выходу Windows, настроенному как 5.1.", "Equalizer APO must already be installed and attached to a Windows output configured as 5.1.", "Equalizer APO muss installiert und mit einem als 5.1 konfigurierten Windows-Ausgang verbunden sein.", "Equalizer APO doit être installé et associé à une sortie Windows configurée en 5.1."),
        ["destination_title"] = A("Каталог установки", "Installation folder", "Installationsordner", "Dossier d’installation"),
        ["destination_text"] = A("Внутри будут отдельные папки app и extension. Настройки хранятся отдельно.", "Separate app and extension folders will be created. Settings are stored separately.", "Separate Ordner für App und Erweiterung werden erstellt. Einstellungen bleiben getrennt.", "Des dossiers app et extension séparés seront créés. Les réglages sont stockés à part."),
        ["browse"] = A("Обзор…", "Browse…", "Durchsuchen…", "Parcourir…"),
        ["choose"] = A("Выбрать…", "Choose…", "Auswählen…", "Choisir…"),
        ["components"] = A("Компоненты", "Components", "Komponenten", "Composants"),
        ["component_core"] = A("Программа и DSP-ядро", "Application and DSP core", "Anwendung und DSP-Kern", "Application et moteur DSP"),
        ["component_extension"] = A("Chrome extension + Native Messaging", "Chrome extension + Native Messaging", "Chrome-Erweiterung + Native Messaging", "Extension Chrome + Native Messaging"),
        ["component_apo"] = A("Equalizer APO Include + bypass", "Equalizer APO Include + bypass", "Equalizer APO Include + Bypass", "Include Equalizer APO + bypass"),
        ["required"] = A("ОБЯЗАТЕЛЬНО", "REQUIRED", "ERFORDERLICH", "REQUIS"),
        ["after_title"] = A("После установки", "After installation", "Nach der Installation", "Après l’installation"),
        ["desktop_shortcut"] = A("Создать ярлык на рабочем столе", "Create a desktop shortcut", "Desktop-Verknüpfung erstellen", "Créer un raccourci sur le bureau"),
        ["launch_after"] = A("Запустить KAI 5.1 после завершения", "Launch KAI 5.1 when finished", "KAI 5.1 anschließend starten", "Lancer KAI 5.1 à la fin"),
        ["open_extension_after"] = A("Открыть папку расширения", "Open the extension folder", "Erweiterungsordner öffnen", "Ouvrir le dossier de l’extension"),
        ["apo_path_title"] = A("Путь Equalizer APO", "Equalizer APO path", "Equalizer-APO-Pfad", "Chemin Equalizer APO"),
        ["apo_path_text"] = A("Определяется автоматически. Ручной выбор нужен для нестандартной установки.", "Detected automatically. Manual selection is only needed for a custom installation.", "Wird automatisch erkannt. Manuelle Auswahl ist nur bei benutzerdefinierter Installation nötig.", "Détecté automatiquement. Le choix manuel n’est utile que pour une installation personnalisée."),
        ["checks_title"] = A("Готовность системы", "System readiness", "Systembereitschaft", "État du système"),
        ["recheck"] = A("Проверить снова", "Check again", "Erneut prüfen", "Vérifier à nouveau"),
        ["check_windows_ok"] = A("Windows x64 поддерживается", "Windows x64 is supported", "Windows x64 wird unterstützt", "Windows x64 est pris en charge"),
        ["check_windows_bad"] = A("Требуется Windows x64", "Windows x64 is required", "Windows x64 ist erforderlich", "Windows x64 est requis"),
        ["check_admin_ok"] = A("Права администратора получены", "Administrator rights granted", "Administratorrechte vorhanden", "Droits administrateur accordés"),
        ["check_admin_bad"] = A("Запусти Setup от администратора", "Run Setup as administrator", "Setup als Administrator starten", "Lancez Setup en administrateur"),
        ["check_apo_ok"] = A("Equalizer APO доступен:", "Equalizer APO is available:", "Equalizer APO ist verfügbar:", "Equalizer APO est disponible :"),
        ["check_apo_bad"] = A("Equalizer APO не найден или нет записи", "Equalizer APO is missing or not writable", "Equalizer APO fehlt oder ist nicht beschreibbar", "Equalizer APO est absent ou non accessible en écriture"),
        ["check_disk_ok"] = A("Свободного места достаточно", "Enough free disk space", "Genügend freier Speicher", "Espace disque suffisant"),
        ["check_disk_bad"] = A("Недостаточно места в Temp или каталоге", "Not enough space in Temp or destination", "Zu wenig Platz in Temp oder Zielordner", "Espace insuffisant dans Temp ou le dossier cible"),
        ["check_payload_ok"] = A("Встроенный пакет:", "Embedded package:", "Eingebettetes Paket:", "Paquet intégré :"),
        ["check_payload_bad"] = A("В Setup нет встроенного пакета", "Setup has no embedded package", "Setup enthält kein eingebettetes Paket", "Setup ne contient aucun paquet intégré"),
        ["check_chrome_ok"] = A("Google Chrome найден", "Google Chrome found", "Google Chrome gefunden", "Google Chrome détecté"),
        ["check_chrome_bad"] = A("Chrome не найден — можно подключить позже", "Chrome not found — it can be added later", "Chrome nicht gefunden – kann später eingerichtet werden", "Chrome non détecté — ajout possible plus tard"),
        ["ready"] = A("Всё готово к установке", "Ready to install", "Bereit zur Installation", "Prêt pour l’installation"),
        ["ready_text"] = A("Setup установит KAI 5.1 в:", "Setup will install KAI 5.1 to:", "Setup installiert KAI 5.1 nach:", "Setup installera KAI 5.1 dans :"),
        ["not_ready"] = A("Нужно исправить отмеченные пункты", "Some checks need attention", "Einige Prüfungen benötigen Aufmerksamkeit", "Certaines vérifications demandent votre attention"),
        ["not_ready_text"] = A("Система не изменена. Вернись к параметрам или повтори проверку.", "No system changes were made. Go back to options or check again.", "Das System wurde nicht geändert. Kehren Sie zurück oder prüfen Sie erneut.", "Aucune modification n’a été effectuée. Revenez aux options ou vérifiez à nouveau."),
        ["install_initial_title"] = A("Готово к установке", "Ready to install", "Bereit zur Installation", "Prêt pour l’installation"),
        ["install_initial_text"] = A("Нажми «Установить» на предыдущем шаге.", "Click Install on the previous step.", "Klicken Sie im vorherigen Schritt auf Installieren.", "Cliquez sur Installer à l’étape précédente."),
        ["connect_title"] = A("Подключи расширение один раз", "Connect the extension once", "Erweiterung einmal verbinden", "Connectez l’extension une fois"),
        ["connect_text"] = A("Открой chrome://extensions, включи режим разработчика, нажми «Загрузить распакованное» и выбери папку extension.", "Open chrome://extensions, enable Developer mode, choose Load unpacked and select the extension folder.", "Öffnen Sie chrome://extensions, aktivieren Sie den Entwicklermodus, wählen Sie Entpackte Erweiterung laden und den Ordner extension.", "Ouvrez chrome://extensions, activez le mode développeur, choisissez Charger l’extension non empaquetée et le dossier extension."),
        ["open_chrome"] = A("Открыть Chrome Extensions", "Open Chrome Extensions", "Chrome-Erweiterungen öffnen", "Ouvrir les extensions Chrome"),
        ["extension_folder"] = A("Папка extension", "Extension folder", "Erweiterungsordner", "Dossier extension"),
        ["copy_path"] = A("Копировать путь", "Copy path", "Pfad kopieren", "Copier le chemin"),
        ["report_title"] = A("Технический отчёт", "Technical report", "Technischer Bericht", "Rapport technique"),
        ["show_details"] = A("Показать подробности", "Show details", "Details anzeigen", "Afficher les détails"),
        ["hide_details"] = A("Скрыть подробности", "Hide details", "Details ausblenden", "Masquer les détails"),
        ["copy_report"] = A("Копировать отчёт", "Copy report", "Bericht kopieren", "Copier le rapport"),
        ["open_log"] = A("Открыть журнал", "Open log", "Protokoll öffnen", "Ouvrir le journal"),
        ["footer"] = A("ЛОКАЛЬНО • SHA-256 • БЕЗ ОБЛАКА", "LOCAL • SHA-256 • NO CLOUD", "LOKAL • SHA-256 • OHNE CLOUD", "LOCAL • SHA-256 • SANS CLOUD"),
        ["back"] = A("Назад", "Back", "Zurück", "Retour"),
        ["cancel"] = A("Отмена", "Cancel", "Abbrechen", "Annuler"),
        ["next"] = A("Продолжить", "Continue", "Weiter", "Continuer"),
        ["install"] = A("Установить", "Install", "Installieren", "Installer"),
        ["repair"] = A("Восстановить", "Repair", "Reparieren", "Réparer"),
        ["update"] = A("Обновить", "Update", "Aktualisieren", "Mettre à jour"),
        ["finish"] = A("Готово", "Finish", "Fertig", "Terminer"),
        ["phase_prepare"] = A("Подготовка", "Preparing", "Vorbereitung", "Préparation"),
        ["phase_prepare_text"] = A("Система ещё не изменена.", "The system has not been changed yet.", "Das System wurde noch nicht geändert.", "Le système n’a pas encore été modifié."),
        ["phase_extract"] = A("Распаковка пакета", "Extracting package", "Paket wird entpackt", "Extraction du paquet"),
        ["phase_extract_text"] = A("Подготовка автономных компонентов.", "Preparing self-contained components.", "Autonome Komponenten werden vorbereitet.", "Préparation des composants autonomes."),
        ["phase_verify"] = A("Проверка SHA-256", "Verifying SHA-256", "SHA-256 wird geprüft", "Vérification SHA-256"),
        ["phase_verify_text"] = A("Каждый файл проверяется до установки.", "Every file is checked before installation.", "Jede Datei wird vor der Installation geprüft.", "Chaque fichier est vérifié avant l’installation."),
        ["phase_preflight"] = A("Проверка системы", "System check", "Systemprüfung", "Vérification du système"),
        ["phase_copy"] = A("Копирование компонентов", "Copying components", "Komponenten werden kopiert", "Copie des composants"),
        ["phase_commit"] = A("Безопасное обновление", "Safe update", "Sichere Aktualisierung", "Mise à jour sécurisée"),
        ["phase_apo"] = A("Подключение Equalizer APO", "Connecting Equalizer APO", "Equalizer APO wird verbunden", "Connexion à Equalizer APO"),
        ["phase_native"] = A("Связь с Chrome", "Connecting Chrome", "Chrome wird verbunden", "Connexion à Chrome"),
        ["phase_shortcuts"] = A("Создание ярлыков", "Creating shortcuts", "Verknüpfungen werden erstellt", "Création des raccourcis"),
        ["phase_uninstall"] = A("Регистрация удаления", "Registering uninstall", "Deinstallation wird registriert", "Enregistrement de la désinstallation"),
        ["phase_complete"] = A("Финальная проверка", "Final check", "Abschlussprüfung", "Vérification finale"),
        ["phase_working"] = A("Не закрывай окно до завершения текущего этапа.", "Do not close the window until this step finishes.", "Schließen Sie das Fenster nicht, bevor dieser Schritt beendet ist.", "Ne fermez pas la fenêtre avant la fin de cette étape."),
        ["done_title"] = A("KAI 5.1 готов", "KAI 5.1 is ready", "KAI 5.1 ist bereit", "KAI 5.1 est prêt"),
        ["done_text"] = A("Программа установлена. Осталось подключить extension в Chrome.", "The app is installed. Connect the extension in Chrome once.", "Die App ist installiert. Verbinden Sie die Erweiterung einmal in Chrome.", "L’application est installée. Connectez l’extension dans Chrome une fois."),
        ["failed_title"] = A("Установка не завершена", "Installation failed", "Installation fehlgeschlagen", "Échec de l’installation"),
        ["failed_text"] = A("Изменения откатились. Причина находится в отчёте.", "Changes were rolled back. The reason is in the report.", "Änderungen wurden zurückgesetzt. Der Grund steht im Bericht.", "Les modifications ont été annulées. La cause figure dans le rapport."),
        ["failed_dialog"] = A("KAI 5.1 не установлен.", "KAI 5.1 was not installed.", "KAI 5.1 wurde nicht installiert.", "KAI 5.1 n’a pas été installé."),
        ["wait_close"] = A("Дождись завершения безопасного этапа установки.", "Wait for the current safe installation step to finish.", "Warten Sie, bis der aktuelle sichere Installationsschritt beendet ist.", "Attendez la fin de l’étape d’installation sécurisée."),
        ["destination_dialog"] = A("Выберите каталог установки KAI 5.1", "Choose the KAI 5.1 installation folder", "Installationsordner für KAI 5.1 wählen", "Choisissez le dossier d’installation de KAI 5.1"),
        ["apo_dialog"] = A("Выберите папку config Equalizer APO", "Choose the Equalizer APO config folder", "Equalizer-APO-config-Ordner wählen", "Choisissez le dossier config d’Equalizer APO"),
        ["destination_empty"] = A("Выбери каталог установки.", "Choose an installation folder.", "Wählen Sie einen Installationsordner.", "Choisissez un dossier d’installation."),
        ["destination_root"] = A("Нельзя устанавливать прямо в корень диска.", "Installation in a drive root is not allowed.", "Eine Installation direkt im Laufwerksstamm ist nicht erlaubt.", "L’installation à la racine d’un disque est interdite."),
        ["destination_windows"] = A("Нельзя устанавливать внутрь папки Windows.", "Installation inside the Windows folder is not allowed.", "Eine Installation im Windows-Ordner ist nicht erlaubt.", "L’installation dans le dossier Windows est interdite."),
        ["destination_shared"] = A("Выбери отдельную подпапку KAI 5.1, а не общий системный каталог.", "Choose a dedicated KAI 5.1 subfolder, not a shared system folder.", "Wählen Sie einen eigenen KAI-5.1-Unterordner, nicht einen gemeinsamen Systemordner.", "Choisissez un sous-dossier KAI 5.1 dédié, pas un dossier système partagé."),
        ["error_payload_root"] = A("В Setup отсутствует корневая папка пакета.", "The package root is missing from Setup.", "Der Paket-Stammordner fehlt im Setup.", "Le dossier racine du paquet est absent de Setup."),
        ["error_powershell"] = A("Не удалось запустить системный установщик.", "Could not start the system installer.", "Der Systeminstaller konnte nicht gestartet werden.", "Impossible de lancer l’installateur système."),
        ["extension_missing"] = A("Папка extension не найдена.", "The extension folder was not found.", "Der Erweiterungsordner wurde nicht gefunden.", "Le dossier extension est introuvable."),
        ["chrome_missing"] = A("Chrome не найден. Открой chrome://extensions вручную.", "Chrome was not found. Open chrome://extensions manually.", "Chrome wurde nicht gefunden. Öffnen Sie chrome://extensions manuell.", "Chrome est introuvable. Ouvrez chrome://extensions manuellement."),
        ["log_missing"] = A("Журнал ещё не создан.", "The log has not been created yet.", "Das Protokoll wurde noch nicht erstellt.", "Le journal n’a pas encore été créé."),
        ["legal_title"] = A("Лицензия, безопасность и данные", "License, safety and data", "Lizenz, Sicherheit und Daten", "Licence, sécurité et données"),
        ["legal_warning"] = A("KAI изменяет системный звук выбранного устройства. Прочитайте документы и начинайте проверку с низкой громкости.", "KAI changes system audio on the selected device. Read the documents and begin testing at low volume.", "KAI verändert den Systemton des gewählten Geräts. Dokumente lesen und mit niedriger Lautstärke testen.", "KAI modifie le son système du périphérique choisi. Lisez les documents et testez à faible volume."),
        ["legal_open"] = A("Открыть документы", "Open documents", "Dokumente öffnen", "Ouvrir les documents"),
        ["accept_license"] = A("Я прочитал и принимаю Apache-2.0 и условия использования KAI 5.1.", "I have read and accept Apache-2.0 and the KAI 5.1 terms.", "Ich habe Apache-2.0 und die KAI-5.1-Bedingungen gelesen und akzeptiere sie.", "J’ai lu et j’accepte Apache-2.0 et les conditions KAI 5.1."),
        ["accept_audio_risk"] = A("Я понимаю аудиориски и начну проверку с низкой громкости.", "I understand the audio risks and will begin at low volume.", "Ich verstehe die Audiorisiken und beginne mit niedriger Lautstärke.", "Je comprends les risques audio et commencerai à faible volume."),
        ["accept_privacy"] = A("Я ознакомился с локальной обработкой данных в Privacy Notice.", "I have read the local-data processing Privacy Notice.", "Ich habe den Datenschutzhinweis zur lokalen Verarbeitung gelesen.", "J’ai lu la notice relative au traitement local des données."),
        ["check_legal_ok"] = A("Условия и аудиориски приняты", "Terms and audio risks accepted", "Bedingungen und Audiorisiken akzeptiert", "Conditions et risques audio acceptés"),
        ["check_legal_bad"] = A("Нужно принять три подтверждения на шаге «Параметры»", "Accept all three confirmations on the Options step", "Alle drei Bestätigungen unter Optionen akzeptieren", "Acceptez les trois confirmations à l’étape Options")
    };


    private static string[] A(string ru, string en, string de, string fr) => new[] { ru, en, de, fr };
    public static string Get(string language, string key)
    {
        if (!Texts.TryGetValue(key, out var values)) return key;
        return values[language switch { "ru" => 0, "de" => 2, "fr" => 3, _ => 1 }];
    }
}

internal static class LanguageStore
{
    private static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SurroundStudio", "setup-language.txt");
    public static string Read()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var value = File.ReadAllText(FilePath).Trim().ToLowerInvariant();
                if (value is "ru" or "en" or "de" or "fr") return value;
            }
        }
        catch { }
        var system = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return system is "ru" or "en" or "de" or "fr" ? system : "en";
    }
    public static void Write(string language)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); File.WriteAllText(FilePath, language); }
        catch { }
    }
}

internal static class SetupLog
{
    public static string Path { get; } = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SurroundStudio", "setup.log");
    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.AppendAllText(Path, $"{DateTime.UtcNow:O} {message}{Environment.NewLine}", new UTF8Encoding(false));
        }
        catch { }
    }
}

internal sealed record UiPalette(Color Background, Color SidebarTop, Color SidebarBottom, Color SidebarSurface, Color Surface, Color SurfaceAlt, Color SurfaceSoft, Color Notice, Color LogSurface, Color Border, Color Text, Color Muted, Color Accent, Color AccentHover, Color AccentText, Color Success, Color Warning, Color Danger)
{
    public static UiPalette Light { get; } = new(
        Color.FromArgb(247, 239, 233), Color.FromArgb(244, 226, 222), Color.FromArgb(239, 216, 211),
        Color.FromArgb(247, 234, 230), Color.FromArgb(255, 251, 247), Color.FromArgb(246, 232, 226),
        Color.FromArgb(251, 244, 239), Color.FromArgb(249, 235, 229), Color.FromArgb(250, 245, 242),
        Color.FromArgb(221, 199, 191), Color.FromArgb(73, 57, 62), Color.FromArgb(127, 106, 112),
        Color.FromArgb(198, 112, 129), Color.FromArgb(177, 82, 104), Color.White,
        Color.FromArgb(83, 126, 102), Color.FromArgb(169, 117, 54), Color.FromArgb(178, 73, 83));
}

internal static class Ui
{
    public static Font Body(float size = 9.4f, FontStyle style = FontStyle.Regular) => new("Segoe UI", size, style, GraphicsUnit.Point);
    public static Font Heading(float size, FontStyle style = FontStyle.Bold) => new("Bahnschrift", size, style, GraphicsUnit.Point);
    public static Label Label(string text, Color color, float size, FontStyle style = FontStyle.Regular, bool heading = false) => new()
    {
        AutoSize = true, Text = text, ForeColor = color, Font = heading ? Heading(size, style) : Body(size, style), Margin = new Padding(0, 2, 0, 2), BackColor = Color.Transparent
    };
    public static Label Wrap(string text, Color color, float size, int width)
    {
        var label = Label(text, color, size);
        label.MaximumSize = new Size(width, 0);
        return label;
    }
    public static Label Pill(string text, Color background, Color foreground) => new()
    {
        AutoSize = true, Text = text, BackColor = background, ForeColor = foreground, Font = Body(8f, FontStyle.Bold), Padding = new Padding(9, 6, 9, 6), Margin = new Padding(0, 0, 7, 5)
    };
    public static TextBox Input() => new()
    {
        Dock = DockStyle.Fill, BackColor = UiPalette.Light.Surface, ForeColor = UiPalette.Light.Text, BorderStyle = BorderStyle.FixedSingle, Font = Body(9.2f), Margin = new Padding(0, 1, 8, 1)
    };
    public static CheckBox Check(string text, bool value) => new()
    {
        AutoSize = true, Text = text, Checked = value, ForeColor = UiPalette.Light.Text, Font = Body(9f), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new Padding(0, 11, 0, 1)
    };
    public static KButton Button(string text, bool primary, UiPalette palette) => new(palette, text, primary);
    public static GraphicsPath RoundedPath(Rectangle bounds, int radius)
    {
        var d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class GradientPanel : Panel
{
    private readonly UiPalette _theme;
    public GradientPanel(UiPalette theme) { _theme = theme; DoubleBuffered = true; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var brush = new LinearGradientBrush(ClientRectangle, _theme.SidebarTop, _theme.SidebarBottom, 90f);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }
}

internal sealed class RoundedCard : TableLayoutPanel
{
    private readonly UiPalette _theme;
    public RoundedCard(UiPalette theme, Color background)
    {
        _theme = theme; BackColor = background; DoubleBuffered = true; Resize += (_, _) => Shape();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 3 || Height < 3) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Ui.RoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 12);
        using var pen = new Pen(_theme.Border);
        e.Graphics.DrawPath(pen, path);
    }
    private void Shape()
    {
        if (Width < 3 || Height < 3) return;
        using var path = Ui.RoundedPath(new Rectangle(0, 0, Width, Height), 12);
        Region?.Dispose(); Region = new Region(path);
    }
}

internal sealed class KButton : Button
{
    private readonly UiPalette _theme;
    private readonly bool _primary;
    public KButton(UiPalette theme, string text, bool primary)
    {
        _theme = theme; _primary = primary; AutoSize = true; Text = text; FlatStyle = FlatStyle.Flat;
        BackColor = primary ? theme.Accent : theme.SurfaceAlt; ForeColor = primary ? theme.AccentText : theme.Text;
        Font = Ui.Body(9.1f, FontStyle.Bold); Padding = new Padding(13, 7, 13, 7); Margin = new Padding(6, 0, 0, 0); Cursor = Cursors.Hand;
        FlatAppearance.BorderColor = primary ? theme.Accent : theme.Border;
        FlatAppearance.MouseOverBackColor = primary ? theme.AccentHover : theme.Surface;
        Resize += (_, _) => Shape();
        EnabledChanged += (_, _) => { BackColor = Enabled ? (_primary ? _theme.Accent : _theme.SurfaceAlt) : _theme.Border; ForeColor = Enabled ? (_primary ? _theme.AccentText : _theme.Text) : _theme.Muted; };
    }
    private void Shape()
    {
        if (Width < 3 || Height < 3) return;
        using var path = Ui.RoundedPath(new Rectangle(0, 0, Width, Height), 8);
        Region?.Dispose(); Region = new Region(path);
    }
}

internal sealed class KProgressBar : Control
{
    private readonly UiPalette _theme;
    private int _value;
    public KProgressBar(UiPalette theme) { _theme = theme; DoubleBuffered = true; }
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value { get => _value; set { _value = Math.Clamp(value, 0, 100); Invalidate(); } }
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Error { get; set; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using var backgroundPath = Ui.RoundedPath(bounds, Height / 2);
        using var background = new SolidBrush(_theme.Border);
        e.Graphics.FillPath(background, backgroundPath);
        if (_value == 0) return;
        var width = Math.Min(bounds.Width, Math.Max(Height, bounds.Width * _value / 100));
        using var fillPath = Ui.RoundedPath(new Rectangle(0, 0, width, bounds.Height), Height / 2);
        using var fill = new SolidBrush(Error ? _theme.Danger : _theme.Accent);
        e.Graphics.FillPath(fill, fillPath);
    }
}

internal sealed class StepRail : Control
{
    private readonly UiPalette _theme;
    private string[] _titles = Array.Empty<string>();
    private int _current;
    public StepRail(UiPalette theme) { _theme = theme; DoubleBuffered = true; }
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string[] Titles { get => _titles; set { _titles = value; Invalidate(); } }
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CurrentStep { get => _current; set { _current = value; Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (_titles.Length == 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        const int x = 15, first = 32, gap = 62;
        using var line = new Pen(_theme.Border, 2);
        e.Graphics.DrawLine(line, x, first, x, first + gap * (_titles.Length - 1));
        for (var i = 0; i < _titles.Length; i++)
        {
            var y = first + i * gap;
            var active = i == _current;
            var complete = i < _current;
            using var brush = new SolidBrush(active || complete ? _theme.Accent : _theme.Surface);
            using var pen = new Pen(active ? _theme.AccentHover : _theme.Border, active ? 2 : 1);
            e.Graphics.FillEllipse(brush, x - 10, y - 10, 22, 22);
            e.Graphics.DrawEllipse(pen, x - 10, y - 10, 22, 22);
            using var markerFont = Ui.Body(8.2f, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, complete ? "✓" : (i + 1).ToString(), markerFont, new Rectangle(x - 9, y - 9, 20, 20), active || complete ? _theme.AccentText : _theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using var titleFont = Ui.Body(9.1f, active ? FontStyle.Bold : FontStyle.Regular);
            TextRenderer.DrawText(e.Graphics, _titles[i], titleFont, new Rectangle(x + 28, y - 13, Math.Max(0, Width - x - 30), 28), active ? _theme.Text : _theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
