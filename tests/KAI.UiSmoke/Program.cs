using System.Drawing.Imaging;
using SurroundStudio.App;
using SurroundStudio.Core;

Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);

TestDeviceSelectorLaunchPlan();
TestStartupCommand();

var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
var runtimeRoot = Path.Combine(projectRoot, ".ui-smoke", "runtime");
var apoRoot = Path.Combine(runtimeRoot, "apo");
if (Directory.Exists(runtimeRoot)) Directory.Delete(runtimeRoot, true);
Directory.CreateDirectory(apoRoot);
Environment.SetEnvironmentVariable("SURROUND_STUDIO_LOCAL_ROOT", Path.Combine(runtimeRoot, "local"));
Environment.SetEnvironmentVariable("SURROUND_STUDIO_APO_CONFIG_PATH", apoRoot);
Environment.SetEnvironmentVariable("SURROUND_STUDIO_APO_INSTALL_PATH", runtimeRoot);

var output = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(AppContext.BaseDirectory, "desktop-ui-smoke.png");
Directory.CreateDirectory(Path.GetDirectoryName(output)!);

using var form = new StudioForm
{
    StartPosition = FormStartPosition.Manual,
    Location = new Point(-32000, -32000),
    Size = new Size(2048, 864)
};
LogUi.Attach(form);
form.Show();
Application.DoEvents();
form.PerformLayout();
foreach (Control child in form.Controls) child.PerformLayout();
form.Refresh();
Application.DoEvents();
if (form.Icon is null)
    throw new InvalidOperationException("The main window icon is missing.");

using var bitmap = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb);
form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
bitmap.Save(output, ImageFormat.Png);
form.Hide();

var hasLegacyControls = Descendants(form).Any(control =>
    control is TrackBar or NumericUpDown or ComboBox);
if (hasLegacyControls) throw new InvalidOperationException("Legacy native controls remain in StudioForm.");

var meter = Descendants(form).OfType<SixChannelMeter>().SingleOrDefault();
if (meter is null || meter.Width < 300 || meter.Height < 120)
    throw new InvalidOperationException("Six-channel meter is missing or collapsed.");

var graphicEqBands = Descendants(form).OfType<GraphicEqBandControl>().ToArray();
if (graphicEqBands.Length != 10 || graphicEqBands.Any(band => band.Width < 40 || band.Height < 180))
    throw new InvalidOperationException("The built-in ten-band equalizer is missing or collapsed.");

if (!Descendants(form).OfType<StudioButton>().Any(button => button.Text == UiText.T("Вернуть исходные настройки")))
    throw new InvalidOperationException("The restore-defaults action is missing.");

foreach (var genre in new[] { "Рок / Rock", "Хип-хоп / Hip-Hop", "РнБ / R&B" })
{
    if (!Descendants(form).OfType<StudioButton>().Any(button => button.Text == UiText.T(genre)))
        throw new InvalidOperationException($"Genre EQ button is missing: {genre}");
}
if (!Descendants(form).OfType<StudioButton>().Any(button => button.Text == UiText.T("Настройки")))
    throw new InvalidOperationException("The settings navigation page is missing.");
if (!Descendants(form).OfType<StudioToggle>().Any(toggle => toggle.Text == UiText.T("Запускать KAI 5.1 вместе с Windows")))
    throw new InvalidOperationException("The Windows startup setting is missing.");
if (!Descendants(form).OfType<StudioSelect>().Any(select => select.AccessibleName == UiText.T("Сохранённые настройки эквалайзера")))
    throw new InvalidOperationException("The custom EQ preset selector is missing.");

TestSelectMenuLifecycle(form);
TestExtensionPresetSynchronization(form);
form.Close();
Application.DoEvents();
if (form.IsDisposed || form.Visible || form.ShowInTaskbar)
    throw new InvalidOperationException("Closing the window did not keep KAI 5.1 safely in the tray.");
form.RestoreFromTray();
Application.DoEvents();
if (!form.Visible || !form.ShowInTaskbar)
    throw new InvalidOperationException("KAI 5.1 could not be restored from the tray.");

Console.WriteLine($"ui-layout-smoke: ok ({form.Width}x{form.Height})");
Console.WriteLine(output);

static IEnumerable<Control> Descendants(Control root)
{
    foreach (Control child in root.Controls)
    {
        yield return child;
        foreach (var nested in Descendants(child)) yield return nested;
    }
}

static void TestSelectMenuLifecycle(Form form)
{
    var select = Descendants(form).OfType<StudioSelect>().First(control => control.SelectedIndex >= 0);
    typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .Invoke(select, new object[] { EventArgs.Empty });
    Application.DoEvents();
    var field = typeof(StudioSelect).GetField("_activeMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    var menu = field.GetValue(select) as ContextMenuStrip
        ?? throw new InvalidOperationException("StudioSelect did not open its custom menu.");
    menu.Close(ToolStripDropDownCloseReason.ItemClicked);
    Application.DoEvents();
    Application.DoEvents();
    if (!menu.IsDisposed)
        throw new InvalidOperationException("StudioSelect menu was not disposed after the close message completed.");
}

static void TestDeviceSelectorLaunchPlan()
{
    var root = Path.Combine(Path.GetTempPath(), "kai-device-selector-smoke-" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(Path.Combine(root, "qt", "platforms"));
        File.WriteAllBytes(Path.Combine(root, "DeviceSelector.exe"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(root, "qt", "platforms", "qwindows.dll"), Array.Empty<byte>());

        var currentPlan = DeviceSelectorLauncher.CreatePlan(root);
        var startInfo = currentPlan.CreateStartInfo();
        if (currentPlan.ExecutablePath != Path.Combine(root, "DeviceSelector.exe") ||
            currentPlan.WorkingDirectory != root ||
            currentPlan.QtPlatformDirectory != Path.Combine(root, "qt", "platforms") ||
            startInfo.WorkingDirectory != root ||
            !startInfo.UseShellExecute ||
            startInfo.Verb != "runas")
        {
            throw new InvalidOperationException("Device Selector launch plan does not preserve the APO/Qt working directory.");
        }

        File.Delete(Path.Combine(root, "DeviceSelector.exe"));
        File.WriteAllBytes(Path.Combine(root, "Configurator.exe"), Array.Empty<byte>());
        var legacyPlan = DeviceSelectorLauncher.CreatePlan(root);
        if (legacyPlan.ExecutablePath != Path.Combine(root, "Configurator.exe"))
        {
            throw new InvalidOperationException("Legacy Equalizer APO Configurator fallback is broken.");
        }

        File.Delete(Path.Combine(root, "qt", "platforms", "qwindows.dll"));
        try
        {
            DeviceSelectorLauncher.CreatePlan(root);
            throw new InvalidOperationException("A selector without the Qt platform plug-in was accepted.");
        }
        catch (FileNotFoundException)
        {
            // Expected preflight failure.
        }
        File.WriteAllBytes(Path.Combine(root, "qt", "platforms", "qwindows.dll"), Array.Empty<byte>());

        File.Delete(Path.Combine(root, "Configurator.exe"));
        try
        {
            DeviceSelectorLauncher.CreatePlan(root);
            throw new InvalidOperationException("A missing selector executable was accepted.");
        }
        catch (FileNotFoundException)
        {
            // Expected preflight failure.
        }
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void TestStartupCommand()
{
    var command = StartupRegistration.BuildCommand(Application.ExecutablePath);
    if (!command.StartsWith('"') || !command.EndsWith("\" --background", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("The Windows startup command is not quoted or is missing background mode.");
    }
}

static void TestExtensionPresetSynchronization(StudioForm form)
{
    var setDirty = typeof(StudioForm).GetMethod(
        "SetDirty",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    var refresh = typeof(StudioForm).GetMethod(
        "RefreshRuntimeState",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    var selectPreset = typeof(StudioForm).GetMethod(
        "SelectPreset",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    var selectedPreset = typeof(StudioForm).GetField(
        "_selectedPreset",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    setDirty.Invoke(form, new object[] { true });
    new StudioController().ApplyPreset("stereo");
    refresh.Invoke(form, Array.Empty<object>());
    if (!string.Equals(selectedPreset.GetValue(form) as string, "stereo", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("A preset selected in the extension is overwritten by a dirty desktop form.");
    }

    selectPreset.Invoke(form, new object[] { "club" });
    refresh.Invoke(form, Array.Empty<object>());
    if (!string.Equals(selectedPreset.GetValue(form) as string, "club", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("A local preset draft is overwritten by the desktop refresh timer.");
    }
    setDirty.Invoke(form, new object[] { false });
}
