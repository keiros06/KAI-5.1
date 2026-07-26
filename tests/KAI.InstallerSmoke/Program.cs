using KAI.Installer;

if (args is ["--legal-preview", var previewLanguage])
{
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    Application.Run(new LegalDialog(previewLanguage));
    return;
}

var missingMarkers = new[]
{
    "missing from the embedded package",
    "отсутствует во встроенном пакете",
    "fehlt im eingebetteten Paket",
    "absent du paquet"
};

var firstDocument = LegalDocuments.Read("EULA", "ru");
if (missingMarkers.Any(marker => firstDocument.Contains(marker, StringComparison.OrdinalIgnoreCase)))
{
    Console.WriteLine("installer-legal-smoke: skipped (test assembly has no release payload)");
}
else
{
    var checkedDocuments = 0;
    foreach (var language in new[] { "ru", "en", "de", "fr" })
    {
        foreach (var kind in new[] { "EULA", "PRIVACY", "THIRD-PARTY-NOTICES" })
        {
            var document = LegalDocuments.Read(kind, language);
            if (document.Length < 200 || missingMarkers.Any(marker =>
                    document.Contains(marker, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Embedded legal document is unavailable: {kind}-{language}");
            }
            checkedDocuments++;
        }
    }
    Console.WriteLine($"installer-legal-smoke: ok ({checkedDocuments} documents)");

    var formattedDocument = LegalRtfFormatter.Format(firstDocument, UiPalette.Light);
    if (!formattedDocument.Contains(@"\sa170", StringComparison.Ordinal) ||
        !formattedDocument.Contains(@"\sl288", StringComparison.Ordinal) ||
        !formattedDocument.Contains(@"\keepn", StringComparison.Ordinal))
    {
        throw new InvalidOperationException("Legal document typography is not applied.");
    }
    Console.WriteLine("installer-legal-typography-smoke: ok");
}

var chromeStart = InstallerForm.CreateChromeExtensionsStartInfo(@"C:\Chrome\chrome.exe");
if (chromeStart.UseShellExecute || chromeStart.FileName != @"C:\Chrome\chrome.exe" ||
    !chromeStart.ArgumentList.SequenceEqual(new[] { "--new-tab", "chrome://extensions/" }))
{
    throw new InvalidOperationException("Chrome extensions launch arguments are not preserved.");
}
Console.WriteLine("installer-chrome-launch-smoke: ok");

var ultraWideBounds = InstallerForm.CalculateInitialBounds(new Rectangle(0, 0, 3440, 1400), new Size(900, 640));
if (ultraWideBounds.Width != 1380 || ultraWideBounds.Height != 900 ||
    ultraWideBounds.Left != 1030 || ultraWideBounds.Top != 250)
{
    throw new InvalidOperationException($"Installer ultrawide bounds are not centered and complete: {ultraWideBounds}");
}
var smallBounds = InstallerForm.CalculateInitialBounds(new Rectangle(0, 0, 1024, 700), new Size(900, 640));
if (smallBounds.Right > 1024 || smallBounds.Bottom > 700 || smallBounds.Width < 900 || smallBounds.Height < 640)
{
    throw new InvalidOperationException($"Installer small-screen bounds escape the working area: {smallBounds}");
}
var constrainedDpiBounds = InstallerForm.CalculateInitialBounds(new Rectangle(0, 0, 1024, 700), new Size(1350, 960));
if (constrainedDpiBounds.Left < 0 || constrainedDpiBounds.Top < 0 ||
    constrainedDpiBounds.Right > 1024 || constrainedDpiBounds.Bottom > 700)
{
    throw new InvalidOperationException($"Installer DPI-scaled minimum escapes the working area: {constrainedDpiBounds}");
}
Console.WriteLine("installer-responsive-bounds-smoke: ok");

TestInstallerNavigationLayout();

if (args is ["--launch-chrome", var chromePath])
{
    using var process = System.Diagnostics.Process.Start(
        InstallerForm.CreateChromeExtensionsStartInfo(chromePath));
    if (process is null) throw new InvalidOperationException("Chrome process did not start.");
    Console.WriteLine("installer-chrome-live-launch: ok");
}

static void TestInstallerNavigationLayout()
{
    foreach (var (percent, scale) in new[] { (100, 1f), (125, 1.25f), (150, 1.5f) })
    {
        using var form = new InstallerForm(false)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-32000, -32000),
            ShowInTaskbar = false
        };
        if (scale != 1f) form.Scale(new SizeF(scale, scale));
        form.ClientSize = new Size((int)Math.Round(900 * scale), (int)Math.Round(640 * scale));
        form.Show();
        Application.DoEvents();

        for (var step = 0; step < 4; step++)
        {
            AssertStep(form, step, false, percent);
        }
        AssertStep(form, 3, true, percent);
        form.Hide();
    }
    Console.WriteLine("installer-navigation-layout-smoke: ok (100%, 125%, 150%; all steps)");
}

static void AssertStep(InstallerForm form, int step, bool installed, int percent)
{
    form.ShowStepForLayoutTest(step, installed);
    PerformLayoutTree(form);
    Application.DoEvents();

    var client = form.ClientRectangle;
    var footer = BoundsInForm(form.FooterForLayoutTest, form);
    var pageHost = BoundsInForm(form.PageHostForLayoutTest, form);
    if (!client.Contains(footer))
        throw new InvalidOperationException($"Footer is clipped at {percent}% DPI simulation, step {step}: {footer} in {client}");
    if (pageHost.Bottom > footer.Top)
        throw new InvalidOperationException($"Page content overlaps footer at {percent}% DPI simulation, step {step}.");

    var visibleButtons = form.NavigationForLayoutTest.Where(button => button.Visible).ToArray();
    if (visibleButtons.Length == 0)
        throw new InvalidOperationException($"No navigation action is visible at step {step}.");
    foreach (var button in visibleButtons)
    {
        var bounds = BoundsInForm(button, form);
        if (!client.Contains(bounds) || !footer.Contains(bounds))
            throw new InvalidOperationException($"Navigation button '{button.Text}' is clipped at {percent}% DPI simulation, step {step}: {bounds}");
    }
}

static Rectangle BoundsInForm(Control control, Form form)
{
    var origin = form.PointToClient(control.PointToScreen(Point.Empty));
    return new Rectangle(origin, control.Size);
}

static void PerformLayoutTree(Control root)
{
    root.PerformLayout();
    foreach (Control child in root.Controls) PerformLayoutTree(child);
}
