using System.Runtime.InteropServices;

namespace PCMonitorUSB.Core;

public readonly record struct VolumeState(int Level, bool Muted);

/// <summary>Default playback device master volume through Windows Core Audio (no third-party code).</summary>
public static class SystemVolume
{
    public static VolumeState? TryRead()
    {
        try
        {
            return WithEndpoint(endpoint =>
            {
                Check(endpoint.GetMasterVolumeLevelScalar(out var level));
                Check(endpoint.GetMute(out var muted));
                return new VolumeState(ToPercent(level), muted);
            });
        }
        catch (Exception ex)
        {
            LogOnce("Volume do Windows indisponível: " + ex.Message);
            return null;
        }
    }

    public static bool TrySetLevel(int percent)
    {
        try
        {
            return WithEndpoint(endpoint =>
            {
                var context = Guid.Empty;
                Check(endpoint.SetMasterVolumeLevelScalar(Math.Clamp(percent, 0, 100) / 100f, ref context));
                if (percent > 0)
                {
                    Check(endpoint.GetMute(out var muted));
                    if (muted) Check(endpoint.SetMute(false, ref context));
                }
                return true;
            });
        }
        catch (Exception ex)
        {
            SimpleLog.Warn("Falha ao ajustar o volume: " + ex.Message);
            return false;
        }
    }

    public static bool TrySetMute(bool muted)
    {
        try
        {
            return WithEndpoint(endpoint =>
            {
                var context = Guid.Empty;
                Check(endpoint.SetMute(muted, ref context));
                return true;
            });
        }
        catch (Exception ex)
        {
            SimpleLog.Warn("Falha ao alterar o mudo: " + ex.Message);
            return false;
        }
    }

    public static int ToPercent(float scalar) => (int)Math.Round(Math.Clamp(scalar, 0f, 1f) * 100f);

    private static T WithEndpoint<T>(Func<IAudioEndpointVolume, T> action)
    {
        object? enumeratorObject = null;
        IMMDevice? device = null;
        object? endpointObject = null;
        try
        {
            enumeratorObject = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true)!);
            var enumerator = (IMMDeviceEnumerator)enumeratorObject!;
            Check(enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out device));
            var iid = typeof(IAudioEndpointVolume).GUID;
            Check(device.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out endpointObject));
            return action((IAudioEndpointVolume)endpointObject);
        }
        finally
        {
            if (endpointObject is not null) Marshal.ReleaseComObject(endpointObject);
            if (device is not null) Marshal.ReleaseComObject(device);
            if (enumeratorObject is not null) Marshal.ReleaseComObject(enumeratorObject);
        }
    }

    private static void Check(int hresult)
    {
        if (hresult < 0) Marshal.ThrowExceptionForHR(hresult);
    }

    private static int _logged;
    private static void LogOnce(string message)
    {
        if (Interlocked.Exchange(ref _logged, 1) == 0) SimpleLog.Warn(message);
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
