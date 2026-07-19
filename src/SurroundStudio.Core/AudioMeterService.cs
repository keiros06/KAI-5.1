using System.Runtime.InteropServices;

namespace SurroundStudio.Core;

public sealed record AudioMeterSnapshot(
    string DeviceId,
    float MasterPeak,
    IReadOnlyList<float> ChannelPeaks,
    string Error)
{
    public bool Available => DeviceId.Length > 0 && Error.Length == 0;

    public static AudioMeterSnapshot Unavailable(string error = "") =>
        new(string.Empty, 0, Array.Empty<float>(), error);
}

public static class AudioMeterService
{
    public static AudioMeterSnapshot ReadDefaultRender()
    {
        object? enumeratorObject = null;
        IMMDevice? device = null;
        object? meterObject = null;
        try
        {
            enumeratorObject = new MMDeviceEnumeratorComObject();
            var enumerator = (IMMDeviceEnumerator)enumeratorObject;
            ThrowIfFailed(enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device));
            ThrowIfFailed(device.GetId(out var deviceId));

            var meterId = typeof(IAudioMeterInformation).GUID;
            ThrowIfFailed(device.Activate(ref meterId, ClsCtx.All, IntPtr.Zero, out meterObject));
            var meter = (IAudioMeterInformation)meterObject;
            ThrowIfFailed(meter.GetPeakValue(out var masterPeak));
            ThrowIfFailed(meter.GetMeteringChannelCount(out var count));
            var peaks = count > 0 ? new float[count] : Array.Empty<float>();
            if (count > 0)
            {
                ThrowIfFailed(meter.GetChannelsPeakValues(count, peaks));
            }

            return new AudioMeterSnapshot(
                NormalizeEndpointId(deviceId),
                Math.Clamp(masterPeak, 0, 1),
                peaks.Select(value => Math.Clamp(value, 0, 1)).ToArray(),
                string.Empty);
        }
        catch (Exception error)
        {
            return AudioMeterSnapshot.Unavailable(error.Message);
        }
        finally
        {
            Release(meterObject);
            Release(device);
            Release(enumeratorObject);
        }
    }

    internal static string NormalizeEndpointId(string? value)
    {
        var text = (value ?? string.Empty).Trim();
        var brace = text.LastIndexOf('{');
        return brace >= 0 ? text[brace..].ToLowerInvariant() : text.ToLowerInvariant();
    }

    private static void ThrowIfFailed(int result)
    {
        if (result < 0) Marshal.ThrowExceptionForHR(result);
    }

    private static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            try { Marshal.FinalReleaseComObject(value); }
            catch { }
        }
    }

    private enum EDataFlow
    {
        Render = 0,
        Capture = 1,
        All = 2
    }

    private enum ERole
    {
        Console = 0,
        Multimedia = 1,
        Communications = 2
    }

    [Flags]
    private enum ClsCtx : uint
    {
        InprocServer = 0x1,
        InprocHandler = 0x2,
        LocalServer = 0x4,
        RemoteServer = 0x10,
        All = InprocServer | InprocHandler | LocalServer | RemoteServer
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private sealed class MMDeviceEnumeratorComObject;

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig]
        int EnumAudioEndpoints(EDataFlow dataFlow, uint stateMask, out IntPtr devices);

        [PreserveSig]
        int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice device);

        [PreserveSig]
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);

        [PreserveSig]
        int RegisterEndpointNotificationCallback(IntPtr callback);

        [PreserveSig]
        int UnregisterEndpointNotificationCallback(IntPtr callback);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig]
        int Activate(
            ref Guid interfaceId,
            ClsCtx classContext,
            IntPtr activationParameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);

        [PreserveSig]
        int OpenPropertyStore(uint access, out IntPtr properties);

        [PreserveSig]
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);

        [PreserveSig]
        int GetState(out uint state);
    }

    [ComImport]
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        [PreserveSig]
        int GetPeakValue(out float peak);

        [PreserveSig]
        int GetMeteringChannelCount(out int channelCount);

        [PreserveSig]
        int GetChannelsPeakValues(
            int channelCount,
            [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] peakValues);

        [PreserveSig]
        int QueryHardwareSupport(out uint hardwareSupportMask);
    }
}
