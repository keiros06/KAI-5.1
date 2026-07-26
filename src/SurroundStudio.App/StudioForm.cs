using System.Diagnostics;
using System.Globalization;
using SurroundStudio.Core;

namespace SurroundStudio.App;

internal sealed partial class StudioForm : Form
{
    private readonly StudioTheme _theme = ThemePreference.IsDark ? StudioTheme.Dark : StudioTheme.Light;
    private readonly StudioController _controller = new();
    private readonly Dictionary<string, Control> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StudioButton> _navigation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StudioButton> _presetButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SliderBinding> _sliders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ChannelRow> _channelRows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StudioNumber> _crossoverInputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GraphicEqBandControl> _graphicEqBands = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 1200 };
    private readonly System.Windows.Forms.Timer _meterTimer = new() { Interval = 80 };
    private readonly Panel _pageHost;
    private readonly Label _statusBadge;
    private readonly Label _saveStateLabel;
    private readonly Label _trackLabel;
    private readonly Label _sourceLabel;
    private readonly Label _profileLabel;
    private readonly Label _errorLabel;
    private readonly Label _diagnosticsLabel;
    private readonly Label _meterStatusLabel;
    private readonly SixChannelMeter _channelMeter;
    private readonly RoomLayoutVisual _roomVisual;
    private readonly StudioButton _applyButton;
    private readonly StudioToggle _enabledToggle;
    private readonly StudioToggle _autoSwitchToggle;
    private readonly StudioToggle _upmixToggle;
    private readonly StudioToggle _calibrationToggle;
    private readonly StudioToggle _bassManagementToggle;
    private readonly StudioToggle _graphicEqToggle;
    private readonly StudioToggle _startWithWindowsToggle;
    private readonly StudioSelect _layoutCombo;
    private readonly TextBox _domainsText = new();
    private readonly DataGridView _rulesGrid = new();
    private readonly StudioSelect _languageCombo;
    private readonly StudioSelect _windowModeCombo;
    private readonly StudioSelect _customEqPresetCombo;
    private string _diagnosticsTechnicalReport = string.Empty;

    private StudioState _state = new();
    private string _selectedPreset = "jetaudio";
    private bool _loading;
    private bool _dirty;
    private bool _meterMetadataLoaded;
    private string _meterEndpointId = string.Empty;

    public StudioForm() : this(false)
    {
    }

    internal StudioForm(bool startHidden)
    {
        _startHidden = startHidden;
        Text = "KAI 5.1";
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1040, 720);
        Size = new Size(1380, 900);
        BackColor = _theme.Background;
        ForeColor = _theme.Text;
        Font = StudioUi.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;

        _layoutCombo = new StudioSelect(_theme);
        _languageCombo = new StudioSelect(_theme);
        _windowModeCombo = new StudioSelect(_theme);
        _customEqPresetCombo = new StudioSelect(_theme);

        _statusBadge = StudioUi.Label(_theme, "ПОДКЛЮЧЕНИЕ", _theme.Muted, 9, FontStyle.Bold);
        _saveStateLabel = StudioUi.Label(_theme, "Все изменения сохранены", _theme.Muted, 8.5f);
        _trackLabel = StudioUi.Label(_theme, "Нет активного трека", _theme.Text, 13, FontStyle.Bold);
        _sourceLabel = StudioUi.Label(_theme, "Расширение не подключено", _theme.Muted, 9);
        _profileLabel = StudioUi.Label(_theme, "Профиль: обход", _theme.Muted, 9);
        _errorLabel = StudioUi.Label(_theme, string.Empty, _theme.Danger, 9);
        _diagnosticsLabel = StudioUi.Label(_theme, "Диагностика ещё не запускалась.", _theme.Muted, 9);
        _meterStatusLabel = StudioUi.Label(_theme, "Ожидание данных от аудиовыхода…", _theme.Muted, 9);
        _channelMeter = new SixChannelMeter(_theme);
        _roomVisual = new RoomLayoutVisual(_theme);
        _applyButton = StudioUi.Button(_theme, "Применить", true);
        _enabledToggle = new StudioToggle(_theme, "Включить KAI 5.1");
        _autoSwitchToggle = new StudioToggle(_theme, "Работать только на выбранных сайтах");
        _upmixToggle = new StudioToggle(_theme, "Преобразовывать стерео в 5.1");
        _calibrationToggle = new StudioToggle(_theme, "Учитывать расстояние до колонок");
        _bassManagementToggle = new StudioToggle(_theme, "Направлять низкие частоты в сабвуфер");
        _graphicEqToggle = new StudioToggle(_theme, "Включить эквалайзер");
        _startWithWindowsToggle = new StudioToggle(_theme, "Запускать KAI 5.1 вместе с Windows");

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = _theme.Background,
            ColumnCount = 2,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 0, 28)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 248));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _pageHost = new Panel { Dock = DockStyle.Fill, BackColor = _theme.Background };
        var sidebar = BuildSidebar();
        root.Controls.Add(sidebar, 0, 0);
        root.SetRowSpan(sidebar, 2);
        root.Controls.Add(BuildHeader(), 1, 0);
        root.Controls.Add(_pageHost, 1, 1);
        Controls.Add(root);

        BuildPages();
        UiText.Apply(this);
        InitializeTray();
        ShowPage("mix");
        WireEvents();
        LoadState();
        Shown += (_, _) =>
        {
            ApplyWindowPreference();
            if (_startHidden)
            {
                _startHidden = false;
                HideToTray(showNotice: false);
            }
        };

        _refreshTimer.Tick += (_, _) => RefreshRuntimeState();
        _refreshTimer.Start();
        _meterTimer.Tick += (_, _) => RefreshMeters();
        _meterTimer.Start();
    }

    private Control BuildSidebar()
    {
        var sidebar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = _theme.Sidebar,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(20, 22, 20, 18)
        };
        sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var brand = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = _theme.Sidebar
        };
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        var iconBox = new PictureBox
        {
            Size = new Size(38, 38),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = Icon?.ToBitmap(),
            Margin = new Padding(0, 4, 8, 0)
        };
        brand.Controls.Add(iconBox, 0, 0);
        brand.SetRowSpan(iconBox, 2);
        var brandName = StudioUi.Label(_theme, "KAI 5.1", _theme.Text, 17, FontStyle.Bold);
        brandName.Font = StudioUi.Heading(17);
        brandName.Dock = DockStyle.Fill;
        brandName.TextAlign = ContentAlignment.BottomLeft;
        var brandCaption = StudioUi.Label(_theme, "SURROUND PROCESSOR", _theme.Accent, 7.7f, FontStyle.Bold);
        brandCaption.Dock = DockStyle.Fill;
        brandCaption.TextAlign = ContentAlignment.TopLeft;
        brand.Controls.Add(brandName, 1, 0);
        brand.Controls.Add(brandCaption, 1, 1);
        sidebar.Controls.Add(brand, 0, 0);

        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = _theme.Sidebar,
            Margin = new Padding(0, 10, 0, 0)
        };
        foreach (var item in new[]
        {
            ("mix", "Микс и профили"),
            ("calibration", "Калибровка комнаты"),
            ("automation", "Сайты и правила"),
            ("diagnostics", "Проверка системы"),
            ("settings", "Настройки")
        })
        {
            var button = StudioUi.Button(_theme, item.Item2);
            button.AutoSize = false;
            button.Size = new Size(208, 46);
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(14, 0, 0, 0);
            button.Margin = new Padding(0, 0, 0, 7);
            button.Tag = item.Item1;
            button.AccessibleDescription = "Раздел KAI 5.1";
            button.Click += (_, _) => ShowPage((string)button.Tag);
            _navigation[item.Item1] = button;
            nav.Controls.Add(button);
        }
        sidebar.Controls.Add(nav, 0, 1);

        var note = StudioUi.Label(
            _theme,
            "Звук обрабатывается только на этом компьютере.\nРасширение видит лишь название трека и состояние воспроизведения.",
            _theme.Muted,
            8.5f);
        note.Dock = DockStyle.Bottom;
        note.MaximumSize = new Size(202, 0);
        note.Margin = new Padding(4, 18, 4, 18);
        sidebar.Controls.Add(note, 0, 2);

        var footer = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            ColumnCount = 1,
            BackColor = _theme.Sidebar
        };

        var version = StudioUi.Label(_theme, "KAI 5.1 · локальная версия", _theme.Muted, 7.8f);
        version.Margin = new Padding(5, 7, 0, 0);
        footer.Controls.Add(version);
        sidebar.Controls.Add(footer, 0, 3);
        return sidebar;
    }

    private Control BuildHeader()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _theme.Surface,
            Padding = Padding.Empty
        };
        var header = new TableLayoutPanel
        {
            BackColor = _theme.Surface,
            ColumnCount = 2,
            Padding = new Padding(0, 17, 0, 13)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var text = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
        var title = StudioUi.Label(_theme, "Управление пространственным звуком", _theme.Text, 17, FontStyle.Bold);
        title.Font = StudioUi.Heading(17);
        var subtitle = StudioUi.Label(
            _theme,
            "Объёмный звук браузера на всех колонках",
            _theme.Muted,
            9);
        text.Controls.Add(title);
        text.Controls.Add(subtitle);
        header.Controls.Add(text, 0, 0);

        var actions = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 2,
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        _statusBadge.AutoSize = false;
        _statusBadge.Size = new Size(118, 36);
        _statusBadge.TextAlign = ContentAlignment.MiddleCenter;
        _statusBadge.BackColor = _theme.SurfaceAlt;
        _statusBadge.Margin = new Padding(0, 2, 10, 0);
        _applyButton.AutoSize = false;
        _applyButton.Size = new Size(130, 42);
        _applyButton.Enabled = false;
        _applyButton.Click += (_, _) => SaveAll();
        actions.Controls.Add(_statusBadge, 0, 0);
        actions.Controls.Add(_applyButton, 1, 0);
        actions.SetColumnSpan(_saveStateLabel, 2);
        _saveStateLabel.Dock = DockStyle.Fill;
        _saveStateLabel.TextAlign = ContentAlignment.TopRight;
        actions.Controls.Add(_saveStateLabel, 0, 1);
        header.Controls.Add(actions, 1, 0);
        host.Controls.Add(header);
        void AlignHeader()
        {
            var width = Math.Min(1420, Math.Max(560, host.ClientSize.Width - 64));
            header.SetBounds(Math.Max(32, (host.ClientSize.Width - width) / 2), 0, width, host.ClientSize.Height);
        }
        host.SizeChanged += (_, _) => AlignHeader();
        AlignHeader();
        return host;
    }

    private void BuildPages()
    {
        _pages["mix"] = BuildMixPage();
        _pages["calibration"] = BuildCalibrationPage();
        _pages["automation"] = BuildAutomationPage();
        _pages["diagnostics"] = BuildDiagnosticsPage();
        _pages["settings"] = BuildSettingsPage();
        foreach (var page in _pages.Values)
        {
            page.Visible = false;
            _pageHost.Controls.Add(page);
        }
    }

    private Control BuildMixPage()
    {
        var flow = CreatePage(
            "Микс и профили",
            "Выбери характер звучания, отрегулируй громкость колонок и настрой эквалайзер под музыку.");

        var now = AddCard(flow, "Сейчас играет");
        _trackLabel.MaximumSize = new Size(900, 48);
        _sourceLabel.MaximumSize = new Size(900, 24);
        _errorLabel.MaximumSize = new Size(900, 48);
        now.Controls.Add(_trackLabel);
        now.Controls.Add(_sourceLabel);
        now.Controls.Add(_profileLabel);
        now.Controls.Add(_errorLabel);


        var presets = AddCard(
            flow,
            "Профиль звучания",
            "Профиль задаёт распределение звука между фронтами, центром, сабвуфером и тылами.");
        var presetFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = true,
            Margin = new Padding(0, 10, 0, 0)
        };
        foreach (var item in new[]
        {
            ("jetaudio", "KAI Spatial"),
            ("reference", "Нейтральный"),
            ("immersive", "Объёмный"),
            ("club", "Клуб"),
            ("stereo", "Только фронты (стерео)"),
            ("native51", "Исходный 5.1")
        })
        {
            var button = StudioUi.Button(_theme, item.Item2);
            button.Tag = item.Item1;
            button.Click += (_, _) => SelectPreset((string)button.Tag);
            _presetButtons[item.Item1] = button;
            presetFlow.Controls.Add(button);
        }
        presets.Controls.Add(presetFlow);

        var meter = AddCard(
            flow,
            "Живой сигнал 5.1",
            "Фактические пики каналов стандартного аудиовыхода Windows. Индикатор ничего не меняет в системной громкости.");
        _meterStatusLabel.Dock = DockStyle.Fill;
        _meterStatusLabel.Margin = new Padding(0, 9, 0, 0);
        meter.Controls.Add(_meterStatusLabel);
        _channelMeter.Dock = DockStyle.Fill;
        _channelMeter.Margin = new Padding(0, 4, 0, 0);
        meter.Controls.Add(_channelMeter);

        var levels = AddCard(
            flow,
            "Уровни и пространство",
            "0 дБ — максимальный безопасный уровень. Для общей громкости используй Windows или усилитель.",
            fullWidth: true);
        AddSlider(levels, "masterGainDb", "Общий уровень", -18, 0, 0.1, 1, "дБ");
        AddSlider(levels, "headroomDb", "Дополнительное снижение", -18, 0, 0.1, 1, "дБ");
        AddSlider(levels, "frontLevelDb", "Передние колонки", -18, 0, 0.1, 1, "дБ");
        AddSlider(levels, "centerLevelDb", "Центр", -24, 0, 0.1, 1, "дБ");
        AddSlider(levels, "surroundLevelDb", "Тылы", -24, 0, 0.1, 1, "дБ");
        AddSlider(levels, "lfeLevelDb", "Сабвуфер", -24, 0, 0.1, 1, "дБ");
        AddSlider(levels, "surroundSeparation", "Сила атмосферы", 0, 1, 0.01, 0, "%", 100);
        AddSlider(levels, "rearOutputGainDb", "Усиление выхода тылов", 0, 3, 0.1, 1, "дБ");
        AddSlider(levels, "surroundDelayMs", "Задержка тылов", 0, 35, 0.1, 1, "мс");
        var resetLevels = StudioUi.Button(_theme, "Сбросить только уровни профиля");
        resetLevels.Margin = new Padding(0, 12, 0, 0);
        resetLevels.Click += (_, _) => ResetProfileLevels();
        levels.Controls.Add(resetLevels);

        var equalizer = AddCard(
            flow,
            "Встроенный эквалайзер",
            "Меняет характер звучания сразу на всех колонках. Готовые профили применяются одним нажатием.",
            fullWidth: true);
        _graphicEqToggle.Dock = DockStyle.Fill;
        equalizer.Controls.Add(_graphicEqToggle);

        var eqActions = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = true,
            Margin = new Padding(0, 9, 0, 0)
        };
        foreach (var preset in new[]
        {
            ("flat", "Ровный"),
            ("warm", "Тёплый"),
            ("vocal", "Вокал"),
            ("detail", "Детальный"),
            ("bass", "Больше баса"),
            ("rock", "Рок / Rock"),
            ("hiphop", "Хип-хоп / Hip-Hop"),
            ("rnb", "РнБ / R&B")
        })
        {
            var button = StudioUi.Button(_theme, preset.Item2);
            button.Click += (_, _) => ApplyGraphicEqPreset(preset.Item1, applyImmediately: true);
            eqActions.Controls.Add(button);
        }
        var resetEq = StudioUi.Button(_theme, "Сбросить в 0 дБ", true);
        resetEq.Click += (_, _) => ApplyGraphicEqPreset("flat", enable: false, applyImmediately: true);
        eqActions.Controls.Add(resetEq);
        equalizer.Controls.Add(eqActions);

        var customPresets = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            Margin = new Padding(0, 8, 0, 0),
            BackColor = _theme.Surface
        };
        customPresets.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        customPresets.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        customPresets.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _customEqPresetCombo.Dock = DockStyle.Fill;
        _customEqPresetCombo.AccessibleName = "Сохранённые настройки эквалайзера";
        _customEqPresetCombo.SelectedValueChanged += (_, _) =>
        {
            if (!_loading && _customEqPresetCombo.SelectedValue is { Length: > 0 } name)
            {
                ApplyCustomGraphicEqPreset(name);
            }
        };
        var saveCustom = StudioUi.Button(_theme, "Сохранить свой", true);
        var deleteCustom = StudioUi.Button(_theme, "Удалить");
        saveCustom.Click += (_, _) => SaveCustomGraphicEqPreset();
        deleteCustom.Click += (_, _) => DeleteCustomGraphicEqPreset();
        customPresets.Controls.Add(_customEqPresetCombo, 0, 0);
        customPresets.Controls.Add(saveCustom, 1, 0);
        customPresets.Controls.Add(deleteCustom, 2, 0);
        equalizer.Controls.Add(customPresets);

        var bands = new TableLayoutPanel
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Height = 230,
            ColumnCount = GraphicEqualizer.Bands.Count,
            Margin = new Padding(0, 9, 0, 0),
            BackColor = _theme.Surface
        };
        foreach (var band in GraphicEqualizer.Bands)
        {
            bands.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10));
            var control = new GraphicEqBandControl(_theme, band.DisplayName)
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(2, 0, 2, 0),
                Tag = band.Key
            };
            control.ValueChanged += MarkDirty;
            _graphicEqBands[band.Key] = control;
            bands.Controls.Add(control);
        }
        equalizer.Controls.Add(bands);
        return flow;
    }

    private Control BuildCalibrationPage()
    {
        var flow = CreatePage(
            "Калибровка комнаты",
            "Укажи расстояние до каждой колонки и выровняй их громкость в месте прослушивания.");

        AddCard(
            flow,
            "Что такое фильтр комнаты?",
            "Фильтр комнаты исправляет особенности помещения по измерениям микрофона. Если таких измерений нет, оставь «Нет фильтра» — для обычного стерео → 5.1 он не нужен.",
            fullWidth: true);

        var roomVisual = AddCard(
            flow,
            "Схема комнаты",
            "Вид сверху: линии показывают расстояние до места прослушивания, подписи — громкость каждой колонки.",
            fullWidth: true);
        _roomVisual.Dock = DockStyle.Fill;
        _roomVisual.Height = 300;
        roomVisual.Controls.Add(_roomVisual);

        var channels = AddCard(
            flow,
            "Колонки",
            "Измеряй расстояние от точки прослушивания до акустического центра каждой колонки.",
            fullWidth: true);
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            Margin = new Padding(0, 12, 0, 0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        foreach (var header in new[] { "Колонка", "Громкость, дБ", "Расстояние, м", "Фильтр комнаты", "Добавить", "Действие" })
        {
            grid.Controls.Add(StudioUi.Label(_theme, header, _theme.Muted, 8.2f, FontStyle.Bold));
        }

        foreach (var channel in new[]
        {
            ("FL", "Фронт левый"), ("FR", "Фронт правый"), ("C", "Центр"),
            ("SUB", "Сабвуфер"), ("RL", "Тыл левый"), ("RR", "Тыл правый")
        })
        {
            var trim = StudioUi.NumberField(_theme, -15, 6, 0.1m);
            var distance = StudioUi.NumberField(_theme, 0.1m, 30, 0.01m, 2);
            var eqState = StudioUi.Label(_theme, "Нет фильтра · необязательно", _theme.Muted, 8.5f);
            eqState.Dock = DockStyle.Fill;
            eqState.TextAlign = ContentAlignment.MiddleLeft;
            var import = StudioUi.Button(_theme, "Добавить фильтр");
            var remove = StudioUi.Button(_theme, "Удалить");
            import.AutoSize = false;
            import.Size = new Size(116, 36);
            remove.AutoSize = false;
            remove.Size = new Size(106, 36);
            trim.ValueChanged += (_, eventArgs) => { MarkDirty(trim, eventArgs); UpdateRoomVisualDraft(); };
            distance.ValueChanged += (_, eventArgs) => { MarkDirty(distance, eventArgs); UpdateRoomVisualDraft(); };
            import.Click += (_, _) => ImportEqualizer(channel.Item1);
            remove.Click += (_, _) => RemoveEqualizer(channel.Item1);
            var name = StudioUi.Label(_theme, channel.Item2, _theme.Text, 9.2f, FontStyle.Bold);
            name.Dock = DockStyle.Fill;
            name.TextAlign = ContentAlignment.MiddleLeft;
            grid.Controls.Add(name);
            grid.Controls.Add(trim);
            grid.Controls.Add(distance);
            grid.Controls.Add(eqState);
            grid.Controls.Add(import);
            grid.Controls.Add(remove);
            _channelRows[channel.Item1] = new ChannelRow(trim, distance, eqState, import, remove);
        }
        channels.Controls.Add(grid);

        var bass = AddCard(
            flow,
            "Низкие частоты",
            "Если включено, KAI направляет низкие частоты в сабвуфер. Для исходного многоканального звука дорожка сабвуфера сохраняется без изменений.");
        _bassManagementToggle.Dock = DockStyle.Fill;
        bass.Controls.Add(_bassManagementToggle);
        _layoutCombo.SetItems(new[]
        {
            ("auto", UiText.T("Автоматически (рекомендуется)")),
            ("rear", UiText.T("Задние RL/RR (типичная 5.1)")),
            ("side", UiText.T("Боковые SL/SR"))
        });
        _layoutCombo.SelectedIndexChanged += (_, eventArgs) => { MarkDirty(_layoutCombo, eventArgs); UpdateRoomVisualDraft(); };
        bass.Controls.Add(CreateFieldRow("Расположение тылов", _layoutCombo));
        AddCrossoverInput(bass, "front", "Передние колонки: от", 60);
        AddCrossoverInput(bass, "center", "Центр: от", 80);
        AddCrossoverInput(bass, "surround", "Тылы: от", 90);
        AddCrossoverInput(bass, "lfe", "Сабвуфер: до", 90);
        return flow;
    }

    private Control BuildAutomationPage()
    {
        var flow = CreatePage(
            "Сайты и правила",
            "Расширение передаёт только домен, название и исполнителя. Аудио остаётся в Windows и никуда не загружается.");

        var domains = AddCard(
            flow,
            "Разрешённые сайты",
            "Один домен на строку. Автоматический режим не затронет остальные сайты.");
        _domainsText.Multiline = true;
        _domainsText.ScrollBars = ScrollBars.Vertical;
        _domainsText.Dock = DockStyle.Fill;
        _domainsText.Height = 120;
        _domainsText.MinimumSize = new Size(400, 120);
        _domainsText.BackColor = _theme.Surface;
        _domainsText.ForeColor = _theme.Text;
        _domainsText.BorderStyle = BorderStyle.FixedSingle;
        _domainsText.Font = StudioUi.Body(9.5f);
        _domainsText.TextChanged += MarkDirty;
        domains.Controls.Add(_domainsText);

        var rules = AddCard(
            flow,
            "Автопрофили",
            "Все непустые условия строки должны совпасть. Пример: music.yandex.ru + Hans Zimmer → Immersive.",
            fullWidth: true);
        ConfigureRulesGrid();
        rules.Controls.Add(_rulesGrid);
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
        var addButton = StudioUi.Button(_theme, "Добавить правило");
        var removeButton = StudioUi.Button(_theme, "Удалить выбранное");
        addButton.Click += (_, _) =>
        {
            _rulesGrid.Rows.Add(true, string.Empty, string.Empty, string.Empty, "jetaudio");
            MarkDirty(addButton, EventArgs.Empty);
        };
        removeButton.Click += (_, _) =>
        {
            foreach (DataGridViewRow row in _rulesGrid.SelectedRows)
            {
                if (!row.IsNewRow)
                {
                    _rulesGrid.Rows.Remove(row);
                }
            }
            MarkDirty(removeButton, EventArgs.Empty);
        };
        actions.Controls.Add(addButton);
        actions.Controls.Add(removeButton);
        rules.Controls.Add(actions);
        return flow;
    }

    private Control BuildDiagnosticsPage()
    {
        var flow = CreatePage(
            "Диагностика",
            "Проверяет, готовы ли Windows, колонки и расширение к объёмному звуку.");
        var report = AddCard(flow, "Состояние системы", fullWidth: true);
        _diagnosticsLabel.MaximumSize = new Size(900, 0);
        report.Controls.Add(_diagnosticsLabel);
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        var refresh = StudioUi.Button(_theme, "Обновить");
        var selector = StudioUi.Button(_theme, "Подключить аудиоустройство", true);
        var sound = StudioUi.Button(_theme, "Звук Windows");
        var config = StudioUi.Button(_theme, "Папка обработки");
        var copy = StudioUi.Button(_theme, "Копировать отчёт");
        refresh.Click += (_, _) => RefreshDiagnostics();
        selector.Click += (_, _) => DeviceSelectorLauncher.Launch(this);
        sound.Click += (_, _) => Launch("control.exe", "mmsys.cpl");
        config.Click += (_, _) => Launch(AppPaths.GetApoConfigPath() ?? string.Empty);
        copy.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_diagnosticsLabel.Text))
            {
                Clipboard.SetText(string.IsNullOrWhiteSpace(_diagnosticsTechnicalReport) ? _diagnosticsLabel.Text : _diagnosticsTechnicalReport);
                _saveStateLabel.Text = UiText.T("Отчёт скопирован");
            }
        };
        buttons.Controls.Add(refresh);
        buttons.Controls.Add(selector);
        buttons.Controls.Add(sound);
        buttons.Controls.Add(config);
        buttons.Controls.Add(copy);
        report.Controls.Add(buttons);

        AddCard(
            flow,
            "Порядок проверки",
            "1. В Windows выбери для колонок режим «5.1 Surround».\n" +
            "2. Нажми «Подключить аудиоустройство» и выбери используемые колонки.\n" +
            "3. Проверь все шесть каналов стандартным тестом Windows.\n" +
            "4. После этого включи KAI и настрой уровни под себя.");
        return flow;
    }

    private ResponsivePagePanel CreatePage(string title, string subtitle)
    {
        var page = new ResponsivePagePanel(_theme);
        var intro = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Margin = Padding.Empty,
            BackColor = _theme.Background
        };
        var titleLabel = StudioUi.Label(_theme, title, _theme.Text, 22, FontStyle.Bold);
        titleLabel.Font = StudioUi.Heading(22);
        var subtitleLabel = StudioUi.Label(_theme, subtitle, _theme.Muted, 9.5f);
        subtitleLabel.MaximumSize = new Size(920, 0);
        intro.Controls.Add(titleLabel);
        intro.Controls.Add(subtitleLabel);
        page.AddBlock(intro, fullWidth: true);
        return page;
    }

    private RoundedCard AddCard(ResponsivePagePanel page, string title, string? subtitle = null, bool fullWidth = false)
    {
        var card = StudioUi.Card(_theme, title, subtitle);
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.AddBlock(card, fullWidth);
        return card;
    }

    private void AddSlider(
        TableLayoutPanel card,
        string key,
        string label,
        double minimum,
        double maximum,
        double step,
        int decimals,
        string unit,
        double displayMultiplier = 1)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            Margin = new Padding(0, 7, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 35));
        var trackScale = 100;
        var track = new StudioSlider(_theme)
        {
            Minimum = (int)Math.Round(minimum * trackScale),
            Maximum = (int)Math.Round(maximum * trackScale),
            Dock = DockStyle.Fill,
            Height = 34,
            Margin = new Padding(6, 0, 6, 0)
        };
        var number = StudioUi.NumberField(
            _theme,
            (decimal)(minimum * displayMultiplier),
            (decimal)(maximum * displayMultiplier),
            (decimal)(step * displayMultiplier),
            decimals);
        var unitLabel = StudioUi.Label(_theme, unit, _theme.Muted, 8.5f);
        unitLabel.Dock = DockStyle.Fill;
        unitLabel.TextAlign = ContentAlignment.MiddleLeft;
        var binding = new SliderBinding(track, number, trackScale, displayMultiplier);
        track.ValueChanged += (_, _) =>
        {
            binding.SyncFromTrack();
            MarkDirty(track, EventArgs.Empty);
        };
        number.ValueChanged += (_, _) =>
        {
            binding.SyncFromNumber();
            MarkDirty(number, EventArgs.Empty);
        };
        var name = StudioUi.Label(_theme, label, _theme.Text, 9.3f, FontStyle.Bold);
        name.Dock = DockStyle.Fill;
        name.TextAlign = ContentAlignment.MiddleLeft;
        row.Controls.Add(name, 0, 0);
        row.Controls.Add(track, 1, 0);
        row.Controls.Add(number, 2, 0);
        row.Controls.Add(unitLabel, 3, 0);
        card.Controls.Add(row);
        _sliders[key] = binding;
    }

    private void AddCrossoverInput(TableLayoutPanel card, string key, string label, decimal value)
    {
        var input = StudioUi.NumberField(_theme, 20, 250, 1, 0);
        input.Value = value;
        input.ValueChanged += MarkDirty;
        _crossoverInputs[key] = input;
        card.Controls.Add(CreateFieldRow(label + ", Гц", input));
    }

    private Control CreateFieldRow(string label, Control input)
    {
        var row = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 6, 0, 0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        var name = StudioUi.Label(_theme, label, _theme.Text, 9.3f, FontStyle.Bold);
        name.Dock = DockStyle.Fill;
        name.TextAlign = ContentAlignment.MiddleLeft;
        input.Dock = DockStyle.Left;
        row.Controls.Add(name, 0, 0);
        row.Controls.Add(input, 1, 0);
        return row;
    }

    private void ConfigureRulesGrid()
    {
        _rulesGrid.Dock = DockStyle.Fill;
        _rulesGrid.Height = 235;
        _rulesGrid.MinimumSize = new Size(500, 235);
        _rulesGrid.AllowUserToAddRows = false;
        StudioUi.StyleGrid(_rulesGrid, _theme);
        _rulesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "enabled", HeaderText = "Вкл", FillWeight = 34 });
        _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "domain", HeaderText = "Домен", FillWeight = 100 });
        _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "artist", HeaderText = "Исполнитель", FillWeight = 110 });
        _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "title", HeaderText = "Название", FillWeight = 120 });
        _rulesGrid.Columns.Add(new DataGridViewComboBoxColumn
        {
            Name = "preset",
            HeaderText = "Профиль",
            FillWeight = 85,
            DataSource = PresetCatalog.Names.ToArray()
        });
        _rulesGrid.CellValueChanged += MarkDirty;
        _rulesGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_rulesGrid.IsCurrentCellDirty)
            {
                _rulesGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        };
    }

    private void WireEvents()
    {
        foreach (var toggle in new[]
        {
            _enabledToggle, _autoSwitchToggle, _upmixToggle, _calibrationToggle, _bassManagementToggle
            , _graphicEqToggle, _startWithWindowsToggle
        })
        {
            toggle.CheckedChanged += MarkDirty;
        }
        KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Control && eventArgs.KeyCode == Keys.S)
            {
                SaveAll();
                eventArgs.SuppressKeyPress = true;
            }
        };
        FormClosing += OnFormClosing;
    }

    private void ShowPage(string name)
    {
        foreach (var page in _pages)
        {
            page.Value.Visible = page.Key.Equals(name, StringComparison.OrdinalIgnoreCase);
            if (_navigation.TryGetValue(page.Key, out var button))
            {
                var active = page.Value.Visible;
                button.BackColor = active ? _theme.Accent : _theme.SurfaceAlt;
                button.ForeColor = active ? _theme.AccentText : _theme.Text;
                button.AccessibleDescription = UiText.T(active ? "Текущий раздел KAI 5.1" : "Раздел KAI 5.1");
            }
        }
        if (name == "diagnostics")
        {
            RefreshDiagnostics();
        }
    }

    private void LoadState()
    {
        try
        {
            _state = _controller.GetState();
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
            RefreshDiagnostics();
        }
        catch (Exception error)
        {
            MessageBox.Show(this, FriendlyErrorText(error.Message), "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void PopulateSettings(StudioSettings settings)
    {
        _loading = true;
        try
        {
            _selectedPreset = settings.PresetName;
            _enabledToggle.Checked = settings.Enabled;
            _autoSwitchToggle.Checked = settings.AutoSwitch;
            _upmixToggle.Checked = settings.UpmixEnabled;
            _calibrationToggle.Checked = settings.CalibrationEnabled;
            _bassManagementToggle.Checked = settings.BassManagementEnabled;
            _graphicEqToggle.Checked = settings.GraphicEqEnabled;
            _startWithWindowsToggle.Checked = StartupRegistration.IsEnabled;
            _layoutCombo.SelectedValue = settings.ChannelLayout is "rear" or "side"
                ? settings.ChannelLayout
                : "auto";
            _domainsText.Text = string.Join(Environment.NewLine, settings.AllowedDomains);
            SetSlider("masterGainDb", settings.MasterGainDb);
            SetSlider("headroomDb", settings.HeadroomDb);
            SetSlider("frontLevelDb", settings.FrontLevelDb);
            SetSlider("centerLevelDb", settings.CenterLevelDb);
            SetSlider("surroundLevelDb", settings.SurroundLevelDb);
            SetSlider("lfeLevelDb", settings.LfeLevelDb);
            SetSlider("surroundSeparation", settings.SurroundSeparation);
            SetSlider("rearOutputGainDb", settings.RearOutputGainDb);
            SetSlider("surroundDelayMs", settings.SurroundDelayMs);
            foreach (var band in GraphicEqualizer.Bands)
            {
                _graphicEqBands[band.Key].GainDb = settings.GraphicEqGainsDb[band.Key];
            }

            foreach (var channel in _channelRows)
            {
                var calibration = settings.Channels[channel.Key];
                channel.Value.Trim.Value = (decimal)calibration.TrimDb;
                channel.Value.Distance.Value = (decimal)calibration.DistanceMeters;
                var connected = settings.EqIncludes.ContainsKey(channel.Key);
                channel.Value.EqState.Text = connected ? "Фильтр подключён" : "Нет фильтра · необязательно";
                channel.Value.EqState.ForeColor = connected ? _theme.Success : _theme.Muted;
                channel.Value.Import.Text = connected ? "Заменить" : "Добавить фильтр";
                channel.Value.Remove.Enabled = connected;
            }
            _roomVisual.SetConfiguration(settings.Channels, settings.ChannelLayout == "side");

            _crossoverInputs["front"].Value = (decimal)settings.FrontCrossoverHz;
            _crossoverInputs["center"].Value = (decimal)settings.CenterCrossoverHz;
            _crossoverInputs["surround"].Value = (decimal)settings.SurroundCrossoverHz;
            _crossoverInputs["lfe"].Value = (decimal)settings.LfeLowPassHz;
            _rulesGrid.Rows.Clear();
            foreach (var rule in settings.Rules)
            {
                _rulesGrid.Rows.Add(rule.Enabled, rule.DomainContains, rule.ArtistContains, rule.TitleContains, rule.PresetName);
            }
            RefreshCustomGraphicEqPresets();
            UpdatePresetButtons();
            SetDirty(false);
        }
        finally
        {
            _loading = false;
        }
    }

    private StudioSettings CollectSettings()
    {
        _rulesGrid.EndEdit();
        // UI edits are a draft until Apply. Never mutate the last persisted
        // state here, otherwise the refresh timer mistakes a local preset
        // click for a newer preset arriving from the extension.
        var settings = CloneSettings(_state.Settings);
        settings.PresetName = _selectedPreset;
        settings.Enabled = _enabledToggle.Checked;
        settings.AutoSwitch = _autoSwitchToggle.Checked;
        settings.UpmixEnabled = _upmixToggle.Checked;
        settings.CalibrationEnabled = _calibrationToggle.Checked;
        settings.BassManagementEnabled = _bassManagementToggle.Checked;
        settings.GraphicEqEnabled = _graphicEqToggle.Checked;
        settings.ChannelLayout = _layoutCombo.SelectedValue is "rear" or "side"
            ? _layoutCombo.SelectedValue
            : "auto";
        settings.AllowedDomains = _domainsText.Lines.ToList();
        settings.MasterGainDb = SliderValue("masterGainDb");
        settings.HeadroomDb = SliderValue("headroomDb");
        settings.FrontLevelDb = SliderValue("frontLevelDb");
        settings.CenterLevelDb = SliderValue("centerLevelDb");
        settings.SurroundLevelDb = SliderValue("surroundLevelDb");
        settings.LfeLevelDb = SliderValue("lfeLevelDb");
        settings.SurroundSeparation = SliderValue("surroundSeparation");
        settings.RearOutputGainDb = SliderValue("rearOutputGainDb");
        settings.SurroundDelayMs = SliderValue("surroundDelayMs");
        settings.GraphicEqGainsDb = GraphicEqualizer.Bands.ToDictionary(
            band => band.Key,
            band => _graphicEqBands[band.Key].GainDb,
            StringComparer.OrdinalIgnoreCase);
        foreach (var channel in _channelRows)
        {
            settings.Channels[channel.Key].TrimDb = (double)channel.Value.Trim.Value;
            settings.Channels[channel.Key].DistanceMeters = (double)channel.Value.Distance.Value;
        }
        settings.FrontCrossoverHz = (double)_crossoverInputs["front"].Value;
        settings.CenterCrossoverHz = (double)_crossoverInputs["center"].Value;
        settings.SurroundCrossoverHz = (double)_crossoverInputs["surround"].Value;
        settings.LfeLowPassHz = (double)_crossoverInputs["lfe"].Value;
        settings.Rules = CollectRules();
        return SettingsSanitizer.Sanitize(settings);
    }

    private List<TrackRule> CollectRules()
    {
        var rules = new List<TrackRule>();
        foreach (DataGridViewRow row in _rulesGrid.Rows)
        {
            if (row.IsNewRow)
            {
                continue;
            }
            rules.Add(new TrackRule
            {
                Enabled = Convert.ToBoolean(row.Cells["enabled"].Value ?? true),
                DomainContains = Convert.ToString(row.Cells["domain"].Value, CultureInfo.InvariantCulture) ?? string.Empty,
                ArtistContains = Convert.ToString(row.Cells["artist"].Value, CultureInfo.InvariantCulture) ?? string.Empty,
                TitleContains = Convert.ToString(row.Cells["title"].Value, CultureInfo.InvariantCulture) ?? string.Empty,
                PresetName = Convert.ToString(row.Cells["preset"].Value, CultureInfo.InvariantCulture) ?? "jetaudio"
            });
        }
        return rules;
    }

    private bool SaveAll()
    {
        try
        {
            _state = _controller.SaveSettings(CollectSettings());
            StartupRegistration.SetEnabled(_startWithWindowsToggle.Checked);
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
            _saveStateLabel.Text = UiText.T(_state.LastError.Length > 0 ? "Не удалось применить настройки" : "Изменения применены");
            return _state.LastError.Length == 0;
        }
        catch (Exception error)
        {
            MessageBox.Show(this, FriendlyErrorText(error.Message), "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void ResetSettings()
    {
        var result = MessageBox.Show(
            this,
            UiText.T("Вернуть все исходные настройки KAI 5.1? Профили, уровни, калибровка, эквалайзер, фильтры комнаты и правила будут сброшены. KAI останется включённым, импортированные TXT-файлы останутся на диске."),
            UiText.T("Сброс настроек"),
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (result != DialogResult.Yes)
        {
            return;
        }

        try
        {
            _state = _controller.ResetSettings();
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
            _saveStateLabel.Text = UiText.T("Исходные настройки восстановлены");
        }
        catch (Exception error)
        {
            MessageBox.Show(this, FriendlyErrorText(error.Message), UiText.T("Сброс настроек"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ResetProfileLevels()
    {
        var defaults = PresetCatalog.Get(_selectedPreset);
        _loading = true;
        try
        {
            SetSlider("masterGainDb", 0);
            SetSlider("headroomDb", 0);
            SetSlider("frontLevelDb", defaults.FrontLevelDb);
            SetSlider("centerLevelDb", defaults.CenterLevelDb);
            SetSlider("surroundLevelDb", defaults.SurroundLevelDb);
            SetSlider("lfeLevelDb", defaults.LfeLevelDb);
            SetSlider("surroundSeparation", defaults.SurroundSeparation);
            SetSlider("rearOutputGainDb", 0);
            SetSlider("surroundDelayMs", defaults.SurroundDelayMs);
        }
        finally
        {
            _loading = false;
        }
        SetDirty(true);
    }

    private void UpdateRoomVisualDraft()
    {
        if (_loading || _channelRows.Count < 6) return;
        var channels = _channelRows.ToDictionary(
            item => item.Key,
            item => new ChannelCalibration
            {
                TrimDb = (double)item.Value.Trim.Value,
                DistanceMeters = (double)item.Value.Distance.Value
            },
            StringComparer.OrdinalIgnoreCase);
        _roomVisual.SetConfiguration(channels, _layoutCombo.SelectedValue == "side");
    }

    private void SelectPreset(string presetName)
    {
        try
        {
            var draft = PresetCatalog.Apply(CollectSettings(), presetName);
            _loading = true;
            _selectedPreset = draft.PresetName;
            _upmixToggle.Checked = draft.UpmixEnabled;
            SetSlider("headroomDb", draft.HeadroomDb);
            SetSlider("frontLevelDb", draft.FrontLevelDb);
            SetSlider("centerLevelDb", draft.CenterLevelDb);
            SetSlider("surroundLevelDb", draft.SurroundLevelDb);
            SetSlider("lfeLevelDb", draft.LfeLevelDb);
            SetSlider("surroundSeparation", draft.SurroundSeparation);
            SetSlider("surroundDelayMs", draft.SurroundDelayMs);
            RefreshCustomGraphicEqPresets();
            UpdatePresetButtons();
            _loading = false;
            SetDirty(true);
        }
        catch (Exception error)
        {
            _loading = false;
            MessageBox.Show(this, FriendlyErrorText(error.Message), "Профиль KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyGraphicEqPreset(string presetName, bool enable = true, bool applyImmediately = false)
    {
        var values = GraphicEqualizer.FromPreset(presetName);
        _loading = true;
        try
        {
            foreach (var band in GraphicEqualizer.Bands)
            {
                _graphicEqBands[band.Key].GainDb = values[band.Key];
            }
            _graphicEqToggle.Checked = enable;
        }
        finally
        {
            _loading = false;
        }
        SetDirty(true);
        if (applyImmediately)
        {
            SaveAll();
        }
    }

    private void UpdatePresetButtons()
    {
        foreach (var item in _presetButtons)
        {
            var active = item.Key.Equals(_selectedPreset, StringComparison.OrdinalIgnoreCase);
            item.Value.BackColor = active ? _theme.Accent : _theme.SurfaceAlt;
            item.Value.ForeColor = active ? _theme.AccentText : _theme.Text;
            item.Value.AccessibleDescription = active ? "Выбранный профиль" : "Профиль звучания";
        }
    }

    private void ImportEqualizer(string channel)
    {
        using var dialog = new OpenFileDialog
        {
            Title = UiText.T("Выбери файл коррекции для колонки ") + channel,
            Filter = "Файлы коррекции (*.txt)|*.txt|Все файлы (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }
        try
        {
            _controller.SaveSettings(CollectSettings());
            _state = _controller.ImportEqualizer(channel, dialog.FileName);
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, FriendlyErrorText(error.Message), UiText.T("Фильтр комнаты"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RemoveEqualizer(string channel)
    {
        try
        {
            _controller.SaveSettings(CollectSettings());
            _state = _controller.RemoveEqualizer(channel);
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, FriendlyErrorText(error.Message), UiText.T("Фильтр комнаты"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RefreshRuntimeState()
    {
        try
        {
            var latest = _controller.GetState();
            _state.Playback = latest.Playback;
            _state.ExtensionConnected = latest.ExtensionConnected;
            _state.EffectiveActive = latest.EffectiveActive;
            _state.EffectivePreset = latest.EffectivePreset;
            _state.LastError = latest.LastError;
            if (_dirty &&
                !_state.Settings.PresetName.Equals(latest.Settings.PresetName, StringComparison.OrdinalIgnoreCase))
            {
                // A preset click in the extension is an explicit user action.
                // Preserve locally edited sliders, but do not let a later
                // desktop Apply overwrite that newly selected preset.
                _selectedPreset = latest.Settings.PresetName;
                _state.Settings.PresetName = latest.Settings.PresetName;
                _upmixToggle.Checked = latest.Settings.UpmixEnabled;
                UpdatePresetButtons();
            }
            else if (!_dirty && SettingsChanged(_state.Settings, latest.Settings))
            {
                _state.Settings = latest.Settings;
                PopulateSettings(latest.Settings);
            }
            else if (!_dirty)
            {
                _state.Settings = latest.Settings;
            }
            RefreshStatus(_state);
        }
        catch
        {
            // Atomic state replacement may briefly race with this read; retry on next tick.
        }
    }

    private void RefreshMeters()
    {
        var snapshot = AudioMeterService.ReadDefaultRender();
        if (!_meterMetadataLoaded || !snapshot.DeviceId.Equals(_meterEndpointId, StringComparison.OrdinalIgnoreCase))
        {
            _meterEndpointId = snapshot.DeviceId;
            _meterMetadataLoaded = true;
            ResolveMeterEndpoint(snapshot);
        }

        if (!snapshot.Available)
        {
            _channelMeter.Push(Array.Empty<float>(), available: false);
            _meterStatusLabel.Text = UiText.T("Измерение недоступно — Windows не вернула уровни сигнала.");
            _meterStatusLabel.ForeColor = _theme.Muted;
            _meterStatusLabel.AccessibleDescription = snapshot.Error;
            return;
        }

        _channelMeter.Push(snapshot.ChannelPeaks, available: true);
        if (snapshot.ChannelPeaks.Count == 6)
        {
            _meterStatusLabel.ForeColor = _theme.Success;
        }
        else
        {
            _meterStatusLabel.ForeColor = _theme.Accent;
        }
    }

    private void ResolveMeterEndpoint(AudioMeterSnapshot snapshot)
    {
        if (!snapshot.Available)
        {
            return;
        }

        try
        {
            var report = _controller.GetDiagnostics();
            var endpoint = report.Endpoints.FirstOrDefault(item => item.IsDefault) ??
                           report.Endpoints.FirstOrDefault(item =>
                               item.Id.Equals(snapshot.DeviceId, StringComparison.OrdinalIgnoreCase));
            var endpointName = string.IsNullOrWhiteSpace(endpoint?.Name)
                ? UiText.T("Стандартный аудиовыход Windows")
                : endpoint.Name;
            var channelCount = endpoint?.Channels > 0 ? endpoint.Channels : snapshot.ChannelPeaks.Count;
            var sideSurrounds = endpoint?.ChannelMask == 0x60F;
            _channelMeter.SetLayout(sideSurrounds);
            _meterStatusLabel.Text = channelCount == 6
                ? $"{endpointName} · 6 {UiText.T("кан.")} · {UiText.T("поканальный мониторинг")}"
                : $"{endpointName} · {channelCount} {UiText.T("кан.")} · {UiText.T("требуется выход 5.1")}";
            _meterStatusLabel.AccessibleDescription = _meterStatusLabel.Text;
        }
        catch
        {
            _channelMeter.SetLayout(sideSurrounds: false);
            _meterStatusLabel.Text = snapshot.ChannelPeaks.Count == 6
                ? $"{UiText.T("Стандартный аудиовыход Windows")} · 6 {UiText.T("кан.")}"
                : UiText.T("Не удалось определить конфигурацию аудиовыхода.");
        }
    }

    private void RefreshStatus(StudioState state)
    {
        string status;
        Color statusColor;
        if (!string.IsNullOrWhiteSpace(state.LastError))
        {
            status = "НУЖНА ПРОВЕРКА";
            statusColor = _theme.Danger;
        }
        else if (state.EffectivePreset.Equals("stereo", StringComparison.OrdinalIgnoreCase))
        {
            status = "СТЕРЕО";
            statusColor = _theme.Accent;
        }
        else if (state.EffectiveActive)
        {
            status = "5.1 АКТИВЕН";
            statusColor = _theme.Success;
        }
        else if (state.Settings.Enabled)
        {
            status = "ГОТОВ";
            statusColor = _theme.Accent;
        }
        else
        {
            status = "ВЫКЛЮЧЕНО";
            statusColor = _theme.Muted;
        }

        _statusBadge.Text = UiText.T(status);
        _statusBadge.ForeColor = statusColor;
        _statusBadge.BackColor = _theme.SurfaceAlt;
        var track = string.Join(" — ", new[] { state.Playback.Artist, state.Playback.Title }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        _trackLabel.Text = track.Length > 0 ? track : UiText.T("Нет активного трека");
        _sourceLabel.Text = state.ExtensionConnected
            ? (state.Playback.Domain.Length > 0
                ? $"{state.Playback.Domain} · {UiText.T(state.Playback.Playing ? "воспроизведение" : "пауза")}"
                : UiText.T("Расширение подключено · ожидание стриминга"))
            : UiText.T("Расширение не подключено");
        _profileLabel.Text = UiText.T("Профиль: ") + UiText.T(ProfileDisplayName(state.EffectivePreset));
        _errorLabel.Text = FriendlyErrorText(state.LastError);
    }

    private void RefreshDiagnostics()
    {
        try
        {
            var report = _controller.GetDiagnostics();
            var activeEndpoints = report.Endpoints
                .Where(endpoint => endpoint.State == 1 || endpoint.EqualizerApoAttached)
                .ToList();
            var output = activeEndpoints.FirstOrDefault(endpoint => endpoint.IsDefault) ?? activeEndpoints.FirstOrDefault();
            var outputReady = activeEndpoints.Any(endpoint =>
                endpoint.IsUsableSurround && endpoint.EqualizerApoAttached && endpoint.PreMixApoAttached);
            var ready = report.ApoInstalled &&
                        report.StudioIncludeInstalled &&
                        report.NativeHostRegistered &&
                        outputReady;

            if (ready && !string.IsNullOrWhiteSpace(_controller.GetState().LastError))
            {
                _state = _controller.RebuildConfig();
                RefreshStatus(_state);
            }

            var visibleLines = new List<string>
            {
                UiText.T(ready ? "ВСЁ ГОТОВО" : "НУЖНА НАСТРОЙКА"),
                string.Empty,
                "• " + UiText.T("Колонки Windows:") + " " +
                    (output is null
                        ? UiText.T("не найдены")
                        : $"{output.Name} · {output.Channels} {UiText.T("кан.")}"),
                "• " + UiText.T("Вывод на 5.1:") + " " + UiText.T(outputReady ? "готов" : "нужно подключить"),
                "• " + UiText.T("Связь с расширением:") + " " + UiText.T(report.NativeHostRegistered ? "готова" : "нужно восстановить установку")
            };
            if (!ready)
            {
                visibleLines.Add(string.Empty);
                visibleLines.Add(UiText.T("Нажми «Подключить аудиоустройство», выбери активные колонки и проверь режим 5.1 в Windows."));
            }
            _diagnosticsLabel.Text = string.Join(Environment.NewLine, visibleLines);
            _diagnosticsLabel.ForeColor = ready ? _theme.Success : _theme.Text;

            var technicalLines = new List<string>
            {
                $"Ready={ready}",
                $"ApoInstalled={report.ApoInstalled}",
                $"StudioIncludeInstalled={report.StudioIncludeInstalled}",
                $"NativeHostRegistered={report.NativeHostRegistered}",
                $"ApoInstallPath={report.ApoInstallPath}",
                $"ApoConfigPath={report.ApoConfigPath}"
            };
            technicalLines.AddRange(activeEndpoints.Select(endpoint =>
                $"Endpoint={endpoint.Name}; Channels={endpoint.Channels}; Rate={endpoint.SampleRate}; Mask=0x{endpoint.ChannelMask:X}; APO={endpoint.EqualizerApoAttached}; PreMix={endpoint.PreMixApoAttached}; PostMix={endpoint.PostMixApoAttached}"));
            _diagnosticsTechnicalReport = string.Join(Environment.NewLine, technicalLines);
        }
        catch (Exception error)
        {
            _diagnosticsLabel.Text = UiText.T("Не удалось завершить проверку. Открой журнал и повтори попытку.");
            _diagnosticsLabel.ForeColor = _theme.Danger;
            _diagnosticsTechnicalReport = error.ToString();
        }
    }
    private void SwitchLanguage(string language)
    {
        if (_dirty)
        {
            var result = MessageBox.Show(
                this,
                UiText.T("Сохранить текущие изменения перед сменой языка?"),
                "KAI 5.1",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);
            if (result == DialogResult.Cancel)
            {
                _languageCombo.SelectedValue = LanguagePreference.Current;
                return;
            }
            if (result == DialogResult.Yes && !SaveAll())
            {
                _languageCombo.SelectedValue = LanguagePreference.Current;
                return;
            }
        }
        LanguagePreference.Save(language);
        Application.Restart();
    }

    private void SwitchTheme()
    {
        if (_dirty)
        {
            var result = MessageBox.Show(
                this,
                UiText.T("Сохранить текущие изменения перед сменой темы?"),
                "KAI 5.1",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);
            if (result == DialogResult.Cancel)
            {
                return;
            }
            if (result == DialogResult.Yes && !SaveAll())
            {
                return;
            }
        }
        ThemePreference.Save(ThemePreference.IsDark ? "light" : "dark");
        Application.Restart();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs eventArgs)
    {
        if (eventArgs.CloseReason == CloseReason.UserClosing && !_exitRequested)
        {
            eventArgs.Cancel = true;
            HideToTray();
            return;
        }
        if (!_dirty || eventArgs.CloseReason == CloseReason.WindowsShutDown)
        {
            return;
        }
        var result = MessageBox.Show(
            this,
            UiText.T("Сохранить изменения перед закрытием?"),
            "KAI 5.1",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question);
        if (result == DialogResult.Cancel || (result == DialogResult.Yes && !SaveAll()))
        {
            eventArgs.Cancel = true;
            _exitRequested = false;
        }
    }

    private void SetDirty(bool value)
    {
        _dirty = value;
        _applyButton.Enabled = value;
        _saveStateLabel.Text = UiText.T(value ? "Есть несохранённые изменения · Ctrl+S" : "Все изменения сохранены");
        _saveStateLabel.ForeColor = value ? _theme.Accent : _theme.Muted;
    }

    private void MarkDirty(object? sender, EventArgs eventArgs)
    {
        if (!_loading)
        {
            SetDirty(true);
        }
    }

    private void SetSlider(string key, double value) => _sliders[key].Set(value);

    private double SliderValue(string key) => _sliders[key].Value;

    private static string ProfileDisplayName(string value) => value switch
    {
        "jetaudio" => "KAI Spatial",
        "reference" => UiText.T("Нейтральный"),
        "immersive" => UiText.T("Объёмный"),
        "club" => UiText.T("Клуб"),
        "stereo" => UiText.T("Только фронты (стерео)"),
        "native51" => UiText.T("Исходный 5.1"),
        "error" => UiText.T("ошибка"),
        _ => UiText.T("обход")
    };

    private static bool SettingsChanged(StudioSettings current, StudioSettings latest) =>
        !string.Equals(
            System.Text.Json.JsonSerializer.Serialize(current, StateStore.JsonOptions),
            System.Text.Json.JsonSerializer.Serialize(latest, StateStore.JsonOptions),
            StringComparison.Ordinal);

    private static StudioSettings CloneSettings(StudioSettings settings) =>
        System.Text.Json.JsonSerializer.Deserialize<StudioSettings>(
            System.Text.Json.JsonSerializer.Serialize(settings, StateStore.JsonOptions),
            StateStore.JsonOptions) ?? new StudioSettings();

    private static void Launch(string fileName, string arguments = "")
    {
        if (string.IsNullOrWhiteSpace(fileName) ||
            (!File.Exists(fileName) && !Directory.Exists(fileName) && fileName.Contains(Path.DirectorySeparatorChar)))
        {
            MessageBox.Show(UiText.T("Файл или каталог не найден:") + " " + fileName, "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Process.Start(new ProcessStartInfo(fileName, arguments) { UseShellExecute = true });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeTray();
            _refreshTimer.Dispose();
            _meterTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record ChannelRow(
        StudioNumber Trim,
        StudioNumber Distance,
        Label EqState,
        StudioButton Import,
        StudioButton Remove);

    private sealed class SliderBinding
    {
        private readonly StudioSlider _track;
        private readonly StudioNumber _number;
        private readonly int _trackScale;
        private readonly double _displayMultiplier;
        private bool _syncing;

        public SliderBinding(
            StudioSlider track,
            StudioNumber number,
            int trackScale,
            double displayMultiplier)
        {
            _track = track;
            _number = number;
            _trackScale = trackScale;
            _displayMultiplier = displayMultiplier;
        }

        public double Value => (double)_number.Value / _displayMultiplier;

        public void Set(double value)
        {
            _syncing = true;
            try
            {
                _track.Value = Math.Clamp(
                    (int)Math.Round(value * _trackScale),
                    _track.Minimum,
                    _track.Maximum);
                _number.Value = Math.Clamp(
                    (decimal)(value * _displayMultiplier),
                    _number.Minimum,
                    _number.Maximum);
            }
            finally
            {
                _syncing = false;
            }
        }

        public void SyncFromTrack()
        {
            if (_syncing)
            {
                return;
            }
            _syncing = true;
            try
            {
                var modelValue = (double)_track.Value / _trackScale;
                _number.Value = Math.Clamp(
                    (decimal)(modelValue * _displayMultiplier),
                    _number.Minimum,
                    _number.Maximum);
            }
            finally
            {
                _syncing = false;
            }
        }

        public void SyncFromNumber()
        {
            if (_syncing)
            {
                return;
            }
            _syncing = true;
            try
            {
                var modelValue = (double)_number.Value / _displayMultiplier;
                _track.Value = Math.Clamp(
                    (int)Math.Round(modelValue * _trackScale),
                    _track.Minimum,
                    _track.Maximum);
            }
            finally
            {
                _syncing = false;
            }
        }
    }
}
