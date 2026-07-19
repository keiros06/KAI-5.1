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
Console.WriteLine("installer-responsive-bounds-smoke: ok");

if (args is ["--launch-chrome", var chromePath])
{
    using var process = System.Diagnostics.Process.Start(
        InstallerForm.CreateChromeExtensionsStartInfo(chromePath));
    if (process is null) throw new InvalidOperationException("Chrome process did not start.");
    Console.WriteLine("installer-chrome-live-launch: ok");
}
