using Microsoft.Win32;

namespace SurroundStudio.Core;

public static class DiagnosticsService
{
    private const string RenderRegistryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
    private const string NameProperty = "{a45c254e-df1c-4efd-8020-67d146a850e0},2";
    private const string DriverProperty = "{b3f8fa53-0004-438e-9003-51a46e139bfc},6";
    private const string DeviceFormatProperty = "{f19f064d-082c-4e27-bc73-6882a1bb8e4c},0";

    public static DiagnosticReport GetReport()
    {
        var meter = AudioMeterService.ReadDefaultRender();
        var installPath = AppPaths.GetApoInstallPath() ?? string.Empty;
        var configPath = AppPaths.GetApoConfigPath() ?? string.Empty;
        var configFile = string.IsNullOrWhiteSpace(configPath) ? string.Empty : Path.Combine(configPath, "config.txt");
        var peaceFile = string.IsNullOrWhiteSpace(configPath) ? string.Empty : Path.Combine(configPath, "peace.txt");
        var configText = File.Exists(configFile) ? File.ReadAllText(configFile) : string.Empty;

        return new DiagnosticReport
        {
            ApoInstallPath = installPath,
            ApoConfigPath = configPath,
            ApoInstalled = Directory.Exists(installPath) && Directory.Exists(configPath),
            StudioIncludeInstalled = configText.Contains(AppPaths.StudioIncludeLine, StringComparison.OrdinalIgnoreCase),
            PeaceIncludeMissing = configText.Contains("Include: peace.txt", StringComparison.OrdinalIgnoreCase) && !File.Exists(peaceFile),
            NativeHostRegistered = IsNativeHostRegistered(),
            DefaultEndpointId = meter.DeviceId,
            MeterChannelCount = meter.ChannelPeaks.Count,
            MeterError = meter.Error,
            Endpoints = ReadEndpoints(meter.DeviceId)
        };
    }

    public static string ResolveChannelLayout(string requestedLayout)
    {
        if (requestedLayout is "rear" or "side")
        {
            return requestedLayout;
        }

        try
        {
            var meter = AudioMeterService.ReadDefaultRender();
            var endpoint = ReadEndpoints(meter.DeviceId)
                .FirstOrDefault(item => item.IsDefault && item.State == 1 && item.Channels >= 6);
            // SPEAKER_SIDE_LEFT / SPEAKER_SIDE_RIGHT are bits 0x200 / 0x400.
            // Classic Windows 5.1 uses back-left/right and mask 0x3F.
            return endpoint is not null && (endpoint.ChannelMask & 0x600) == 0x600
                ? "side"
                : "rear";
        }
        catch
        {
            return "rear";
        }
    }

    private static bool IsNativeHostRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AppPaths.NativeHostRegistryPath);
        return key?.GetValue(null) is string manifestPath && File.Exists(manifestPath);
    }

    private static List<EndpointDiagnostic> ReadEndpoints(string defaultEndpointId)
    {
        var result = new List<EndpointDiagnostic>();
        var apoIds = ReadEqualizerApoIds();
        using var root = Registry.LocalMachine.OpenSubKey(RenderRegistryPath);
        if (root is null)
        {
            return result;
        }

        foreach (var endpointId in root.GetSubKeyNames())
        {
            using var endpoint = root.OpenSubKey(endpointId);
            using var properties = endpoint?.OpenSubKey("Properties");
            using var fxProperties = endpoint?.OpenSubKey("FxProperties");
            if (endpoint is null || properties is null)
            {
                continue;
            }

            var format = properties.GetValue(DeviceFormatProperty) as byte[];
            var parsed = ParseWaveFormat(format);
            var stages = ReadApoStages(endpointId);
            result.Add(new EndpointDiagnostic
            {
                Id = endpointId,
                Name = properties.GetValue(NameProperty) as string ?? endpointId,
                DriverName = properties.GetValue(DriverProperty) as string ?? string.Empty,
                State = Convert.ToInt32(endpoint.GetValue("DeviceState", 0)),
                Channels = parsed.Channels,
                SampleRate = parsed.SampleRate,
                ChannelMask = parsed.ChannelMask,
                EqualizerApoAttached = ContainsApoId(fxProperties, apoIds) || stages.PreMix || stages.PostMix,
                PreMixApoAttached = stages.PreMix,
                PostMixApoAttached = stages.PostMix,
                IsDefault = AudioMeterService.NormalizeEndpointId(endpointId)
                    .Equals(defaultEndpointId, StringComparison.OrdinalIgnoreCase)
            });
        }

        return result
            .OrderByDescending(endpoint => endpoint.State == 1)
            .ThenByDescending(endpoint => endpoint.Channels)
            .ThenBy(endpoint => endpoint.Name)
            .ToList();
    }

    private static (bool PreMix, bool PostMix) ReadApoStages(string endpointId)
    {
        using var key = Registry.LocalMachine.OpenSubKey(
            @"SOFTWARE\EqualizerAPO\Child APOs\" + endpointId);
        if (key is null)
        {
            return (false, false);
        }

        static bool HasGuid(object? value) =>
            value is string text && Guid.TryParse(text, out _);
        return (HasGuid(key.GetValue("PreMixChild")), HasGuid(key.GetValue("PostMixChild")));
    }

    private static HashSet<string> ReadEqualizerApoIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO\Child APOs");
        if (root is null)
        {
            return ids;
        }

        foreach (var childName in root.GetSubKeyNames())
        {
            using var child = root.OpenSubKey(childName);
            if (child is null)
            {
                continue;
            }

            foreach (var valueName in child.GetValueNames())
            {
                if (child.GetValue(valueName) is string value && Guid.TryParse(value, out var id))
                {
                    ids.Add(id.ToString("B"));
                }
            }
        }

        return ids;
    }

    private static bool ContainsApoId(RegistryKey? fxProperties, HashSet<string> apoIds)
    {
        if (fxProperties is null || apoIds.Count == 0)
        {
            return false;
        }

        return fxProperties.GetValueNames()
            .Select(name => fxProperties.GetValue(name))
            .OfType<string>()
            .Any(value => Guid.TryParse(value, out var id) && apoIds.Contains(id.ToString("B")));
    }

    private static (int Channels, int SampleRate, int ChannelMask) ParseWaveFormat(byte[]? data)
    {
        if (data is null || data.Length < 28)
        {
            return (0, 0, 0);
        }

        var offset = data.Length >= 48 && data[0] == 0x41 ? 8 : 0;
        if (data.Length < offset + 24)
        {
            return (0, 0, 0);
        }

        return (
            BitConverter.ToUInt16(data, offset + 2),
            BitConverter.ToInt32(data, offset + 4),
            BitConverter.ToInt32(data, offset + 20));
    }
}
