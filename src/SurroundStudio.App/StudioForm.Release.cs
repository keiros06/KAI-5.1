using SurroundStudio.Core;

namespace SurroundStudio.App;

internal sealed partial class StudioForm
{
    private Control BuildSettingsPage()
    {
        var flow = CreatePage(
            "Настройки",
            "Основные параметры KAI, внешний вид и размер окна собраны в одном месте.");

        var playback = AddCard(
            flow,
            "Основные настройки звука",
            "Рекомендуемые значения уже выбраны. Меняй их только если нужен другой сценарий работы.");
        foreach (var toggle in new[] { _enabledToggle, _autoSwitchToggle, _upmixToggle, _calibrationToggle })
        {
            toggle.Dock = DockStyle.Fill;
            playback.Controls.Add(toggle);
        }
        var resetSettings = StudioUi.Button(_theme, "Вернуть исходные настройки");
        resetSettings.Margin = new Padding(0, 10, 0, 0);
        resetSettings.Click += (_, _) => ResetSettings();
        playback.Controls.Add(resetSettings);

        var background = AddCard(
            flow,
            "Фоновая работа",
            "Крестик сворачивает KAI 5.1 в область уведомлений.");
        _startWithWindowsToggle.Dock = DockStyle.Fill;
        background.Controls.Add(_startWithWindowsToggle);

        var appearance = AddCard(
            flow,
            "Внешний вид",
            "KAI учитывает масштаб Windows и может подстроить окно под любой монитор.");
        _languageCombo.SetItems(LanguagePreference.Choices.Select(choice => (choice.Code, choice.Name)));
        _languageCombo.SelectedValue = LanguagePreference.Current;
        _languageCombo.Dock = DockStyle.Fill;
        _languageCombo.SelectedValueChanged += (_, _) =>
        {
            var language = _languageCombo.SelectedValue;
            if (!_loading && language is not null && language != LanguagePreference.Current)
            {
                SwitchLanguage(language);
            }
        };
        appearance.Controls.Add(CreateFieldRow("Язык интерфейса", _languageCombo));

        _windowModeCombo.SetItems(new[]
        {
            ("auto", UiText.T("Автоматически под монитор")),
            ("compact", UiText.T("Компактное окно")),
            ("spacious", UiText.T("Просторное окно")),
            ("maximized", UiText.T("На весь экран"))
        });
        _windowModeCombo.SelectedValue = WindowPreference.Current;
        _windowModeCombo.Dock = DockStyle.Fill;
        _windowModeCombo.SelectedValueChanged += (_, _) =>
        {
            if (_loading || _windowModeCombo.SelectedValue is not { Length: > 0 } mode)
            {
                return;
            }
            WindowPreference.Save(mode);
            ApplyWindowPreference();
        };
        appearance.Controls.Add(CreateFieldRow("Размер окна", _windowModeCombo));

        var themeButton = StudioUi.Button(
            _theme,
            ThemePreference.IsDark ? "Включить светлую тему" : "Включить мягкую тёмную тему");
        themeButton.Margin = new Padding(0, 10, 0, 0);
        themeButton.Click += (_, _) => SwitchTheme();
        appearance.Controls.Add(themeButton);

        var privacy = AddCard(
            flow,
            "Приватность",
            "Звук остаётся на компьютере. KAI не отправляет треки, настройки, журналы или сведения об устройстве в интернет.");
        privacy.Controls.Add(StudioUi.Label(
            _theme,
            "Расширение передаёт программе только адрес сайта, название трека и состояние воспроизведения.",
            _theme.Text,
            9));
        return flow;
    }

    private void ApplyWindowPreference()
    {
        if (Location.X < -10000 || Location.Y < -10000)
        {
            return;
        }
        var working = Screen.FromControl(this).WorkingArea;
        var mode = WindowPreference.Current;
        if (mode == "maximized")
        {
            WindowState = FormWindowState.Maximized;
            return;
        }

        WindowState = FormWindowState.Normal;
        var target = mode switch
        {
            "compact" => new Size(1180, 760),
            "spacious" => new Size(1480, 920),
            _ => new Size(1380, 900)
        };
        target.Width = Math.Min(target.Width, Math.Max(MinimumSize.Width, working.Width - 48));
        target.Height = Math.Min(target.Height, Math.Max(MinimumSize.Height, working.Height - 48));
        Size = target;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(
            working.Left + Math.Max(0, (working.Width - Width) / 2),
            working.Top + Math.Max(0, (working.Height - Height) / 2));
    }

    private void RefreshCustomGraphicEqPresets()
    {
        var previous = _customEqPresetCombo.SelectedValue;
        var presets = _state.Settings.CustomGraphicEqPresets.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .Select(name => (name, name))
            .ToArray();
        var wasLoading = _loading;
        _loading = true;
        try
        {
            _customEqPresetCombo.SetItems(presets);
            if (previous is not null && _state.Settings.CustomGraphicEqPresets.ContainsKey(previous))
            {
                _customEqPresetCombo.SelectedValue = previous;
            }
        }
        finally
        {
            _loading = wasLoading;
        }
    }

    private void SaveCustomGraphicEqPreset()
    {
        var name = PresetNameDialog.Show(this, _theme);
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var values = GraphicEqualizer.Bands.ToDictionary(
            band => band.Key,
            band => _graphicEqBands[band.Key].GainDb,
            StringComparer.OrdinalIgnoreCase);
        _state.Settings.CustomGraphicEqPresets[name] = values;
        _graphicEqToggle.Checked = true;
        SetDirty(true);
        if (SaveAll())
        {
            RefreshCustomGraphicEqPresets();
            _customEqPresetCombo.SelectedValue = name;
            _saveStateLabel.Text = UiText.T("Свой пресет сохранён");
        }
    }

    private void ApplyCustomGraphicEqPreset(string name)
    {
        if (!_state.Settings.CustomGraphicEqPresets.TryGetValue(name, out var values))
        {
            return;
        }
        _loading = true;
        try
        {
            foreach (var band in GraphicEqualizer.Bands)
            {
                _graphicEqBands[band.Key].GainDb = values[band.Key];
            }
            _graphicEqToggle.Checked = true;
        }
        finally
        {
            _loading = false;
        }
        SetDirty(true);
        SaveAll();
    }

    private void DeleteCustomGraphicEqPreset()
    {
        if (_customEqPresetCombo.SelectedValue is not { Length: > 0 } name)
        {
            return;
        }
        if (MessageBox.Show(
                this,
                UiText.T("Удалить сохранённый пресет?") + " " + name,
                UiText.T("Эквалайзер"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }
        _state.Settings.CustomGraphicEqPresets.Remove(name);
        SetDirty(true);
        SaveAll();
    }
    private static string FriendlyErrorText(string error) =>
        string.IsNullOrWhiteSpace(error)
            ? string.Empty
            : UiText.T("Не удалось применить настройки. Открой «Проверка системы» или журнал, чтобы исправить проблему.");
}

internal static class WindowPreference
{
    private static string Path => System.IO.Path.Combine(AppPaths.LocalRoot, "window-mode.txt");

    public static string Current
    {
        get
        {
            try
            {
                return Normalize(File.ReadAllText(Path));
            }
            catch
            {
                return "auto";
            }
        }
    }

    public static void Save(string value)
    {
        Directory.CreateDirectory(AppPaths.LocalRoot);
        File.WriteAllText(Path, Normalize(value));
    }

    private static string Normalize(string value) => value.Trim().ToLowerInvariant() switch
    {
        "compact" => "compact",
        "spacious" => "spacious",
        "maximized" => "maximized",
        _ => "auto"
    };
}

internal static class PresetNameDialog
{
    public static string? Show(IWin32Window owner, StudioTheme theme)
    {
        using var dialog = new Form
        {
            Text = UiText.T("Сохранить пресет"),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(440, 190),
            BackColor = theme.Background,
            ForeColor = theme.Text,
            Font = StudioUi.Body(),
            AutoScaleMode = AutoScaleMode.Dpi
        };
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(24),
            BackColor = theme.Background
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(StudioUi.Label(theme, "Название пресета", theme.Text, 12, FontStyle.Bold));
        var input = new TextBox
        {
            Dock = DockStyle.Top,
            Height = 38,
            MaxLength = 32,
            BackColor = theme.Surface,
            ForeColor = theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = StudioUi.Body(10),
            Margin = new Padding(0, 10, 0, 14)
        };
        root.Controls.Add(input);
        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = theme.Background
        };
        var save = StudioUi.Button(theme, "Сохранить", true);
        var cancel = StudioUi.Button(theme, "Отмена");
        save.DialogResult = DialogResult.OK;
        cancel.DialogResult = DialogResult.Cancel;
        actions.Controls.Add(save);
        actions.Controls.Add(cancel);
        root.Controls.Add(actions);
        dialog.Controls.Add(root);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.Shown += (_, _) => input.Focus();
        return dialog.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrWhiteSpace(input.Text)
            ? input.Text.Trim()
            : null;
    }
}
