using System.Diagnostics;
using System.Globalization;
using SurroundStudio.Core;

namespace SurroundStudio.App;

internal sealed class MainForm : Form
{
    private readonly StudioController _controller = new();
    private readonly Dictionary<string, Panel> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SliderBinding> _sliders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ChannelRow> _channelRows = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 1200 };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = UiTheme.Background };
    private readonly Label _statusBadge = UiTheme.Label("BYPASS", UiTheme.Muted, 9, FontStyle.Bold);
    private readonly Label _trackLabel = UiTheme.Label("Нет активного трека", UiTheme.Text, 12, FontStyle.Bold);
    private readonly Label _sourceLabel = UiTheme.Label("Расширение не подключено", UiTheme.Muted, 9);
    private readonly Label _profileLabel = UiTheme.Label("Профиль: bypass", UiTheme.Muted, 9);
    private readonly Label _errorLabel = UiTheme.Label(string.Empty, UiTheme.Danger, 9);
    private readonly CheckBox _enabledCheck = CreateCheckBox("Главный DSP-переключатель");
    private readonly CheckBox _autoSwitchCheck = CreateCheckBox("Автоматически только на разрешённых стримингах");
    private readonly CheckBox _upmixCheck = CreateCheckBox("Апмикс стерео в 5.1");
    private readonly CheckBox _calibrationCheck = CreateCheckBox("Поканальная калибровка");
    private readonly CheckBox _bassManagementCheck = CreateCheckBox("Бас-менеджмент и кроссоверы");
    private readonly ComboBox _layoutCombo = new();
    private readonly TextBox _domainsText = new();
    private readonly DataGridView _rulesGrid = new();
    private readonly Label _diagnosticsLabel = UiTheme.Label("Диагностика ещё не запускалась.", UiTheme.Muted, 9);
    private readonly Dictionary<string, NumericUpDown> _crossoverInputs = new(StringComparer.OrdinalIgnoreCase);

    private StudioState _state = new();
    private bool _loading;
    private bool _dirty;

    public MainForm()
    {
        Text = "KAI 5.1";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1040, 720);
        Size = new Size(1180, 820);
        BackColor = UiTheme.Background;
        ForeColor = UiTheme.Text;
        Font = UiTheme.Body();

        Controls.Add(_content);
        Controls.Add(BuildSidebar());
        Controls.Add(BuildHeader());

        BuildPages();
        ShowPage("mix");
        LoadState();

        _refreshTimer.Tick += (_, _) => RefreshRuntimeState();
        _refreshTimer.Start();
    }

    private Control BuildHeader()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 88,
            BackColor = UiTheme.Sidebar,
            Padding = new Padding(24, 16, 24, 14)
        };

        var title = UiTheme.Label("KAI 5.1", UiTheme.Text, 18, FontStyle.Bold);
        title.Font = UiTheme.Heading(18);
        title.Location = new Point(24, 15);
        var subtitle = UiTheme.Label("Низколатентный тракт Chrome → Equalizer APO → Realtek 5.1", UiTheme.Muted, 9);
        subtitle.Location = new Point(26, 50);

        _statusBadge.AutoSize = false;
        _statusBadge.TextAlign = ContentAlignment.MiddleCenter;
        _statusBadge.Size = new Size(116, 34);
        _statusBadge.Location = new Point(760, 25);
        _statusBadge.BackColor = UiTheme.CardAlt;

        var applyButton = UiTheme.Button("Применить", true);
        applyButton.AutoSize = false;
        applyButton.Size = new Size(132, 42);
        applyButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        applyButton.Location = new Point(header.Width - 158, 22);
        applyButton.Click += (_, _) => SaveAll();
        header.Resize += (_, _) =>
        {
            applyButton.Left = header.ClientSize.Width - applyButton.Width - 24;
            _statusBadge.Left = applyButton.Left - _statusBadge.Width - 14;
        };

        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        header.Controls.Add(_statusBadge);
        header.Controls.Add(applyButton);
        return header;
    }

    private Control BuildSidebar()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 218,
            BackColor = UiTheme.Sidebar,
            Padding = new Padding(16, 22, 16, 16)
        };

        var marker = UiTheme.Label("5.1 LAB", UiTheme.Accent, 10, FontStyle.Bold);
        marker.Location = new Point(20, 22);
        sidebar.Controls.Add(marker);

        var items = new[]
        {
            ("mix", "Микс и профили"),
            ("calibration", "Калибровка"),
            ("automation", "Треки и правила"),
            ("diagnostics", "Диагностика")
        };

        var top = 70;
        foreach (var item in items)
        {
            var button = UiTheme.Button(item.Item2);
            button.AutoSize = false;
            button.Size = new Size(184, 44);
            button.Location = new Point(16, top);
            button.TextAlign = ContentAlignment.MiddleLeft;
            button.Padding = new Padding(12, 0, 0, 0);
            button.Tag = item.Item1;
            button.Click += (_, _) => ShowPage((string)button.Tag);
            sidebar.Controls.Add(button);
            top += 52;
        }

        var hint = UiTheme.Label("DSP выполняется в Windows.\nРасширение передаёт только\nтрек и play/pause.", UiTheme.Muted, 8.5f);
        hint.Location = new Point(20, 310);
        sidebar.Controls.Add(hint);
        return sidebar;
    }

    private void BuildPages()
    {
        _pages["mix"] = BuildMixPage();
        _pages["calibration"] = BuildCalibrationPage();
        _pages["automation"] = BuildAutomationPage();
        _pages["diagnostics"] = BuildDiagnosticsPage();
        foreach (var page in _pages.Values)
        {
            page.Visible = false;
            _content.Controls.Add(page);
        }
    }

    private Panel BuildMixPage()
    {
        var page = CreatePage();
        var flow = (FlowLayoutPanel)page.Controls[0];
        flow.Controls.Add(PageIntro("Микс и профили", "Точные уровни в dB, матрица KAI Spatial-подобного апмикса и честный запас до клиппинга."));

        var nowCard = UiTheme.CardPanel("Сейчас играет");
        nowCard.Controls.Add(_trackLabel);
        nowCard.Controls.Add(_sourceLabel);
        nowCard.Controls.Add(_profileLabel);
        nowCard.Controls.Add(_errorLabel);
        flow.Controls.Add(nowCard);

        var switches = UiTheme.CardPanel("Состояние тракта", "В автоматическом режиме APO включается только при воспроизведении на разрешённом домене.");
        switches.Controls.Add(_enabledCheck);
        switches.Controls.Add(_autoSwitchCheck);
        switches.Controls.Add(_upmixCheck);
        switches.Controls.Add(_calibrationCheck);
        foreach (var checkBox in new[] { _enabledCheck, _autoSwitchCheck, _upmixCheck, _calibrationCheck })
        {
            checkBox.CheckedChanged += MarkDirty;
        }
        flow.Controls.Add(switches);

        var presets = UiTheme.CardPanel("Характер пространства", "KAI Spatial воспроизводит знакомую схему с подавлением вокального центра в тылах; Reference сохраняет наиболее спокойный баланс.");
        var presetFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 10, 0, 0) };
        AddPresetButton(presetFlow, "KAI Spatial", "jetaudio");
        AddPresetButton(presetFlow, "Reference", "reference");
        AddPresetButton(presetFlow, "Immersive", "immersive");
        AddPresetButton(presetFlow, "Club", "club");
        AddPresetButton(presetFlow, "Stereo", "stereo");
        AddPresetButton(presetFlow, "Native 5.1", "native51");
        presets.Controls.Add(presetFlow);
        flow.Controls.Add(presets);

        var levels = UiTheme.CardPanel("Уровни и пространство", "Положительные значения могут клиппировать. Компенсируй их отрицательным Headroom.");
        AddSlider(levels, "masterGainDb", "Общая громкость", -18, 12, 10, "dB");
        AddSlider(levels, "headroomDb", "Запас до клиппинга", -18, 0, 10, "dB");
        AddSlider(levels, "frontLevelDb", "Фронты L/R", -18, 6, 10, "dB");
        AddSlider(levels, "centerLevelDb", "Центр", -24, 3, 10, "dB");
        AddSlider(levels, "surroundLevelDb", "Тылы", -24, 3, 10, "dB");
        AddSlider(levels, "rearOutputGainDb", "Усиление выхода тылов", 0, 3, 10, "dB");
        AddSlider(levels, "lfeLevelDb", "Сабвуфер / LFE", -24, 6, 10, "dB");
        AddSlider(levels, "surroundSeparation", "Сила атмосферы", 0, 1, 100, string.Empty);
        AddSlider(levels, "surroundDelayMs", "Художественная задержка тылов", 0, 35, 10, "ms");
        flow.Controls.Add(levels);
        return page;
    }

    private Panel BuildCalibrationPage()
    {
        var page = CreatePage();
        var flow = (FlowLayoutPanel)page.Controls[0];
        flow.Controls.Add(PageIntro("Калибровка комнаты", "Расстояние превращается в задержку прихода, trim выравнивает SPL. Для точного EQ импортируй фильтры REW отдельно для каждого канала."));

        var channels = UiTheme.CardPanel("Колонки", "Измеряй расстояние от точки прослушивания до акустического центра каждой колонки.");
        var grid = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 5,
            Margin = new Padding(0, 12, 0, 0),
            Width = 810
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        grid.Controls.Add(UiTheme.Label("Канал", UiTheme.Muted, 8.5f, FontStyle.Bold), 0, 0);
        grid.Controls.Add(UiTheme.Label("Trim, dB", UiTheme.Muted, 8.5f, FontStyle.Bold), 1, 0);
        grid.Controls.Add(UiTheme.Label("Расстояние, м", UiTheme.Muted, 8.5f, FontStyle.Bold), 2, 0);
        grid.Controls.Add(UiTheme.Label("Room EQ", UiTheme.Muted, 8.5f, FontStyle.Bold), 3, 0);

        var channelNames = new[]
        {
            ("FL", "Фронт левый"), ("FR", "Фронт правый"), ("C", "Центр"),
            ("SUB", "Сабвуфер"), ("RL", "Тыл левый"), ("RR", "Тыл правый")
        };
        var rowIndex = 1;
        foreach (var channel in channelNames)
        {
            var trim = UiTheme.Number(-15, 6, 0.1m);
            var distance = UiTheme.Number(0.1m, 30, 0.01m, 2);
            var import = UiTheme.Button("Импорт REW");
            var remove = UiTheme.Button("Сброс");
            trim.ValueChanged += MarkDirty;
            distance.ValueChanged += MarkDirty;
            import.Click += (_, _) => ImportEqualizer(channel.Item1);
            remove.Click += (_, _) => RemoveEqualizer(channel.Item1);
            grid.Controls.Add(UiTheme.Label(channel.Item2, UiTheme.Text, 9.5f, FontStyle.Bold), 0, rowIndex);
            grid.Controls.Add(trim, 1, rowIndex);
            grid.Controls.Add(distance, 2, rowIndex);
            grid.Controls.Add(import, 3, rowIndex);
            grid.Controls.Add(remove, 4, rowIndex);
            _channelRows[channel.Item1] = new ChannelRow(trim, distance, import);
            rowIndex++;
        }
        channels.Controls.Add(grid);
        flow.Controls.Add(channels);

        var bass = UiTheme.CardPanel("Кроссоверы", "Включай только после того, как укажешь реальные возможности акустики. Два каскада дают крутой спад без лишнего баса в сателлитах.");
        bass.Controls.Add(_bassManagementCheck);
        _bassManagementCheck.CheckedChanged += MarkDirty;

        var layoutRow = CreateFieldRow("Физическая раскладка 5.1", _layoutCombo);
        _layoutCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _layoutCombo.BackColor = UiTheme.Background;
        _layoutCombo.ForeColor = UiTheme.Text;
        _layoutCombo.Items.AddRange(new object[] { "Задние RL/RR (маска 0x3F)", "Боковые SL/SR" });
        _layoutCombo.SelectedIndexChanged += MarkDirty;
        bass.Controls.Add(layoutRow);

        AddCrossoverInput(bass, "front", "Фронты HP", 60);
        AddCrossoverInput(bass, "center", "Центр HP", 80);
        AddCrossoverInput(bass, "surround", "Тылы HP", 90);
        AddCrossoverInput(bass, "lfe", "Сабвуфер LP", 90);
        flow.Controls.Add(bass);
        return page;
    }

    private Panel BuildAutomationPage()
    {
        var page = CreatePage();
        var flow = (FlowLayoutPanel)page.Controls[0];
        flow.Controls.Add(PageIntro("Треки и правила", "Расширение читает Media Session и сообщает домен, исполнителя и название. Никакого распознавания аудио или отправки музыки в облако."));

        var domains = UiTheme.CardPanel("Разрешённые стриминги", "Один домен на строку. Автоматический режим не затронет другие сайты.");
        _domainsText.Multiline = true;
        _domainsText.ScrollBars = ScrollBars.Vertical;
        _domainsText.Width = 805;
        _domainsText.Height = 120;
        _domainsText.BackColor = UiTheme.Background;
        _domainsText.ForeColor = UiTheme.Text;
        _domainsText.BorderStyle = BorderStyle.FixedSingle;
        _domainsText.Font = UiTheme.Body(9.5f);
        _domainsText.TextChanged += MarkDirty;
        domains.Controls.Add(_domainsText);
        flow.Controls.Add(domains);

        var rules = UiTheme.CardPanel("Автопрофили", "Все непустые условия строки должны совпасть. Например, домен music.yandex.ru + исполнитель Hans Zimmer → Immersive.");
        ConfigureRulesGrid();
        rules.Controls.Add(_rulesGrid);
        var actions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        var addButton = UiTheme.Button("Добавить правило");
        var removeButton = UiTheme.Button("Удалить выбранное");
        addButton.Click += (_, _) => _rulesGrid.Rows.Add(true, string.Empty, string.Empty, string.Empty, "jetaudio");
        removeButton.Click += (_, _) =>
        {
            foreach (DataGridViewRow row in _rulesGrid.SelectedRows)
            {
                if (!row.IsNewRow)
                {
                    _rulesGrid.Rows.Remove(row);
                }
            }
        };
        actions.Controls.Add(addButton);
        actions.Controls.Add(removeButton);
        rules.Controls.Add(actions);
        flow.Controls.Add(rules);
        return page;
    }

    private Panel BuildDiagnosticsPage()
    {
        var page = CreatePage();
        var flow = (FlowLayoutPanel)page.Controls[0];
        flow.Controls.Add(PageIntro("Диагностика", "Здесь проверяется не наличие красивого ползунка, а реальная шестиканальная конфигурация endpoint и привязка APO."));

        var report = UiTheme.CardPanel("Состояние системы");
        _diagnosticsLabel.MaximumSize = new Size(810, 0);
        report.Controls.Add(_diagnosticsLabel);
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) };
        var refresh = UiTheme.Button("Обновить");
        var selector = UiTheme.Button("Открыть Device Selector", true);
        var windowsSound = UiTheme.Button("Панель звука Windows");
        var configFolder = UiTheme.Button("Папка APO-конфига");
        refresh.Click += (_, _) => RefreshDiagnostics();
        selector.Click += (_, _) => DeviceSelectorLauncher.Launch(this);
        windowsSound.Click += (_, _) => Launch("control.exe", "mmsys.cpl");
        configFolder.Click += (_, _) => Launch(AppPaths.GetApoConfigPath() ?? string.Empty);
        buttons.Controls.Add(refresh);
        buttons.Controls.Add(selector);
        buttons.Controls.Add(windowsSound);
        buttons.Controls.Add(configFolder);
        report.Controls.Add(buttons);
        flow.Controls.Add(report);

        var guidance = UiTheme.CardPanel("Порядок проверки", "1. Windows должна показывать 6 каналов и маску 0x3F.\n2. Device Selector должен привязать Equalizer APO к активным Realtek «Динамикам».\n3. После перезапуска аудиослужбы включи KAI Spatial-профиль и проверь каждый канал тестом Windows.\n4. Только затем измеряй SPL, расстояния и Room EQ.");
        flow.Controls.Add(guidance);
        return page;
    }

    private static Panel CreatePage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Background };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(30, 26, 24, 30),
            BackColor = UiTheme.Background
        };
        page.Controls.Add(flow);
        return page;
    }

    private static Control PageIntro(string title, string subtitle)
    {
        var panel = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 1,
            Width = 860,
            Margin = new Padding(0, 0, 0, 18)
        };
        var titleLabel = UiTheme.Label(title, UiTheme.Text, 22, FontStyle.Bold);
        titleLabel.Font = UiTheme.Heading(22);
        var subtitleLabel = UiTheme.Label(subtitle, UiTheme.Muted, 9.5f);
        subtitleLabel.MaximumSize = new Size(840, 0);
        panel.Controls.Add(titleLabel);
        panel.Controls.Add(subtitleLabel);
        return panel;
    }

    private void AddPresetButton(Control parent, string label, string presetName)
    {
        var button = UiTheme.Button(label, presetName == "jetaudio");
        button.Click += (_, _) => ApplyPreset(presetName);
        parent.Controls.Add(button);
    }

    private void AddSlider(TableLayoutPanel card, string key, string label, double minimum, double maximum, int scale, string unit)
    {
        var row = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 3,
            Width = 810,
            Margin = new Padding(0, 8, 0, 0)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        var track = new TrackBar
        {
            Minimum = (int)Math.Round(minimum * scale),
            Maximum = (int)Math.Round(maximum * scale),
            TickStyle = TickStyle.None,
            Dock = DockStyle.Fill,
            Height = 30,
            BackColor = UiTheme.Card,
            Margin = new Padding(6, 0, 6, 0)
        };
        var output = UiTheme.Label(string.Empty, UiTheme.Accent, 9.5f, FontStyle.Bold);
        output.TextAlign = ContentAlignment.MiddleRight;
        output.AutoSize = false;
        output.Dock = DockStyle.Fill;
        var binding = new SliderBinding(track, output, scale, unit);
        track.ValueChanged += (_, _) =>
        {
            binding.RefreshLabel();
            MarkDirty(track, EventArgs.Empty);
        };
        row.Controls.Add(UiTheme.Label(label, UiTheme.Text, 9.5f, FontStyle.Bold), 0, 0);
        row.Controls.Add(track, 1, 0);
        row.Controls.Add(output, 2, 0);
        card.Controls.Add(row);
        _sliders[key] = binding;
    }

    private void AddCrossoverInput(TableLayoutPanel card, string key, string label, decimal defaultValue)
    {
        var input = UiTheme.Number(20, 250, 1, 0);
        input.Value = defaultValue;
        input.ValueChanged += MarkDirty;
        _crossoverInputs[key] = input;
        card.Controls.Add(CreateFieldRow(label + ", Hz", input));
    }

    private static Control CreateFieldRow(string label, Control input)
    {
        var row = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Width = 810, Margin = new Padding(0, 6, 0, 0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        row.Controls.Add(UiTheme.Label(label, UiTheme.Text, 9.5f, FontStyle.Bold), 0, 0);
        row.Controls.Add(input, 1, 0);
        return row;
    }

    private void ConfigureRulesGrid()
    {
        _rulesGrid.Width = 810;
        _rulesGrid.Height = 230;
        _rulesGrid.BackgroundColor = UiTheme.Background;
        _rulesGrid.GridColor = UiTheme.Border;
        _rulesGrid.BorderStyle = BorderStyle.None;
        _rulesGrid.EnableHeadersVisualStyles = false;
        _rulesGrid.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.CardAlt;
        _rulesGrid.ColumnHeadersDefaultCellStyle.ForeColor = UiTheme.Text;
        _rulesGrid.DefaultCellStyle.BackColor = UiTheme.Background;
        _rulesGrid.DefaultCellStyle.ForeColor = UiTheme.Text;
        _rulesGrid.DefaultCellStyle.SelectionBackColor = UiTheme.AccentDark;
        _rulesGrid.DefaultCellStyle.SelectionForeColor = UiTheme.Text;
        _rulesGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _rulesGrid.AllowUserToAddRows = false;
        _rulesGrid.RowHeadersVisible = false;
        _rulesGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "enabled", HeaderText = "Вкл", FillWeight = 35 });
        _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "domain", HeaderText = "Домен", FillWeight = 100 });
        _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "artist", HeaderText = "Исполнитель", FillWeight = 110 });
        _rulesGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "title", HeaderText = "Название", FillWeight = 120 });
        var presets = new DataGridViewComboBoxColumn
        {
            Name = "preset",
            HeaderText = "Профиль",
            FillWeight = 85,
            DataSource = PresetCatalog.Names.ToArray()
        };
        _rulesGrid.Columns.Add(presets);
        _rulesGrid.CellValueChanged += MarkDirty;
        _rulesGrid.RowsAdded += MarkDirty;
        _rulesGrid.RowsRemoved += MarkDirty;
    }

    private void ShowPage(string name)
    {
        foreach (var page in _pages)
        {
            page.Value.Visible = page.Key.Equals(name, StringComparison.OrdinalIgnoreCase);
        }

        if (name == "diagnostics")
        {
            RefreshDiagnostics();
        }
    }

    private void LoadState()
    {
        _state = _controller.GetState();
        PopulateSettings(_state.Settings);
        RefreshStatus(_state);
        RefreshDiagnostics();
    }

    private void PopulateSettings(StudioSettings settings)
    {
        _loading = true;
        try
        {
            _enabledCheck.Checked = settings.Enabled;
            _autoSwitchCheck.Checked = settings.AutoSwitch;
            _upmixCheck.Checked = settings.UpmixEnabled;
            _calibrationCheck.Checked = settings.CalibrationEnabled;
            _bassManagementCheck.Checked = settings.BassManagementEnabled;
            _layoutCombo.SelectedIndex = settings.ChannelLayout == "side" ? 1 : 0;
            _domainsText.Text = string.Join(Environment.NewLine, settings.AllowedDomains);

            SetSlider("masterGainDb", settings.MasterGainDb);
            SetSlider("headroomDb", settings.HeadroomDb);
            SetSlider("frontLevelDb", settings.FrontLevelDb);
            SetSlider("centerLevelDb", settings.CenterLevelDb);
            SetSlider("surroundLevelDb", settings.SurroundLevelDb);
            SetSlider("rearOutputGainDb", settings.RearOutputGainDb);
            SetSlider("lfeLevelDb", settings.LfeLevelDb);
            SetSlider("surroundSeparation", settings.SurroundSeparation);
            SetSlider("surroundDelayMs", settings.SurroundDelayMs);

            foreach (var channel in _channelRows)
            {
                var calibration = settings.Channels[channel.Key];
                channel.Value.Trim.Value = (decimal)calibration.TrimDb;
                channel.Value.Distance.Value = (decimal)calibration.DistanceMeters;
                channel.Value.ImportButton.Text = settings.EqIncludes.ContainsKey(channel.Key) ? "REW подключен" : "Импорт REW";
            }

            _crossoverInputs["front"].Value = (decimal)settings.FrontCrossoverHz;
            _crossoverInputs["center"].Value = (decimal)settings.CenterCrossoverHz;
            _crossoverInputs["surround"].Value = (decimal)settings.SurroundCrossoverHz;
            _crossoverInputs["lfe"].Value = (decimal)settings.LfeLowPassHz;

            _rulesGrid.Rows.Clear();
            foreach (var rule in settings.Rules)
            {
                _rulesGrid.Rows.Add(rule.Enabled, rule.DomainContains, rule.ArtistContains, rule.TitleContains, rule.PresetName);
            }

            _dirty = false;
        }
        finally
        {
            _loading = false;
        }
    }

    private StudioSettings CollectSettings()
    {
        var settings = _state.Settings;
        settings.Enabled = _enabledCheck.Checked;
        settings.AutoSwitch = _autoSwitchCheck.Checked;
        settings.UpmixEnabled = _upmixCheck.Checked;
        settings.CalibrationEnabled = _calibrationCheck.Checked;
        settings.BassManagementEnabled = _bassManagementCheck.Checked;
        settings.ChannelLayout = _layoutCombo.SelectedIndex == 1 ? "side" : "rear";
        settings.AllowedDomains = _domainsText.Lines.Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        settings.MasterGainDb = SliderValue("masterGainDb");
        settings.HeadroomDb = SliderValue("headroomDb");
        settings.FrontLevelDb = SliderValue("frontLevelDb");
        settings.CenterLevelDb = SliderValue("centerLevelDb");
        settings.SurroundLevelDb = SliderValue("surroundLevelDb");
        settings.RearOutputGainDb = SliderValue("rearOutputGainDb");
        settings.LfeLevelDb = SliderValue("lfeLevelDb");
        settings.SurroundSeparation = SliderValue("surroundSeparation");
        settings.SurroundDelayMs = SliderValue("surroundDelayMs");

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

    private void SaveAll()
    {
        try
        {
            _state = _controller.SaveSettings(CollectSettings());
            _dirty = false;
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyPreset(string presetName)
    {
        try
        {
            _controller.SaveSettings(CollectSettings());
            _state = _controller.ApplyPreset(presetName);
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Не удалось применить профиль", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportEqualizer(string channel)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Выбери экспорт фильтров REW для канала " + channel,
            Filter = "Equalizer APO / текст (*.txt)|*.txt|Все файлы (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _state = _controller.ImportEqualizer(channel, dialog.FileName);
            PopulateSettings(_state.Settings);
            RefreshStatus(_state);
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, "Импорт REW", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RemoveEqualizer(string channel)
    {
        _state = _controller.RemoveEqualizer(channel);
        PopulateSettings(_state.Settings);
        RefreshStatus(_state);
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
            if (!_dirty)
            {
                _state.Settings = latest.Settings;
            }
            RefreshStatus(_state);
        }
        catch
        {
            // The next tick retries after an atomic state-file replacement.
        }
    }

    private void RefreshStatus(StudioState state)
    {
        _statusBadge.Text = state.EffectiveActive ? "DSP ACTIVE" : "BYPASS";
        _statusBadge.ForeColor = state.EffectiveActive ? UiTheme.Success : UiTheme.Muted;
        _statusBadge.BackColor = state.EffectiveActive ? Color.FromArgb(27, 64, 48) : UiTheme.CardAlt;
        var track = string.Join(" — ", new[] { state.Playback.Artist, state.Playback.Title }.Where(value => !string.IsNullOrWhiteSpace(value)));
        _trackLabel.Text = track.Length > 0 ? track : "Нет активного трека";
        _sourceLabel.Text = state.ExtensionConnected
            ? $"{state.Playback.Domain} · {(state.Playback.Playing ? "воспроизведение" : "пауза")}"
            : "Расширение не подключено";
        _profileLabel.Text = "Профиль: " + state.EffectivePreset;
        _errorLabel.Text = state.LastError;
    }

    private void RefreshDiagnostics()
    {
        try
        {
            var report = _controller.GetDiagnostics();
            var lines = new List<string>
            {
                $"Equalizer APO: {(report.ApoInstalled ? "найден" : "не найден")}",
                $"Каталог: {report.ApoConfigPath}",
                $"Include KAI 5.1: {(report.StudioIncludeInstalled ? "подключен" : "не подключен")}",
                $"Native Messaging: {(report.NativeHostRegistered ? "зарегистрирован" : "не зарегистрирован")}",
                report.PeaceIncludeMissing ? "Внимание: config.txt ссылается на отсутствующий peace.txt." : string.Empty,
                string.Empty,
                "Endpoint Windows:"
            };

            foreach (var endpoint in report.Endpoints.Where(endpoint => endpoint.State == 1 || endpoint.EqualizerApoAttached))
            {
                lines.Add($"• {endpoint.Name} / {endpoint.DriverName}: {endpoint.Channels} кан., {endpoint.SampleRate} Гц, mask 0x{endpoint.ChannelMask:X}, APO {(endpoint.EqualizerApoAttached ? "подключен" : "НЕ подключен")}, state {endpoint.State}");
            }

            _diagnosticsLabel.Text = string.Join(Environment.NewLine, lines.Where(line => line is not null));
        }
        catch (Exception error)
        {
            _diagnosticsLabel.Text = "Ошибка диагностики: " + error.Message;
        }
    }

    private void SetSlider(string key, double value) => _sliders[key].Set(value);

    private double SliderValue(string key) => _sliders[key].Value;

    private void MarkDirty(object? sender, EventArgs eventArgs)
    {
        if (!_loading)
        {
            _dirty = true;
        }
    }

    private static CheckBox CreateCheckBox(string text) => new()
    {
        AutoSize = true,
        Text = text,
        ForeColor = UiTheme.Text,
        Font = UiTheme.Body(9.5f, FontStyle.Bold),
        Margin = new Padding(0, 8, 0, 4)
    };

    private static void Launch(string fileName, string arguments = "")
    {
        if (string.IsNullOrWhiteSpace(fileName) || (!File.Exists(fileName) && !Directory.Exists(fileName) && fileName.Contains(Path.DirectorySeparatorChar)))
        {
            MessageBox.Show("Файл или каталог не найден: " + fileName, "KAI 5.1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo(fileName, arguments) { UseShellExecute = true });
    }

    private sealed record ChannelRow(NumericUpDown Trim, NumericUpDown Distance, Button ImportButton);

    private sealed class SliderBinding
    {
        private readonly TrackBar _trackBar;
        private readonly Label _label;
        private readonly int _scale;
        private readonly string _unit;

        public SliderBinding(TrackBar trackBar, Label label, int scale, string unit)
        {
            _trackBar = trackBar;
            _label = label;
            _scale = scale;
            _unit = unit;
        }

        public double Value => (double)_trackBar.Value / _scale;

        public void Set(double value)
        {
            _trackBar.Value = Math.Clamp((int)Math.Round(value * _scale), _trackBar.Minimum, _trackBar.Maximum);
            RefreshLabel();
        }

        public void RefreshLabel()
        {
            var format = _scale >= 100 ? "0.00" : "0.0";
            _label.Text = Value.ToString(format, CultureInfo.InvariantCulture) + (_unit.Length > 0 ? " " + _unit : string.Empty);
        }
    }
}
