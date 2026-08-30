using System.Runtime.InteropServices;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>
/// «Запускать при входе» через SMAppService (macOS 13+).
/// Работает только когда приложение запущено из .app-бандла: системе нужен bundle id.
/// </summary>
internal static class LaunchAtLogin
{
    const string ServiceManagement = "/System/Library/Frameworks/ServiceManagement.framework/ServiceManagement";
    const nint StatusEnabled = 1; // SMAppServiceStatusEnabled

    static readonly IntPtr Service = CreateService();

    public static bool IsSupported => Service != IntPtr.Zero;

    public static bool IsEnabled => IsSupported && GetNInt(Service, Sel("status")) == StatusEnabled;

    public static bool SetEnabled(bool enabled) =>
        IsSupported && GetBool(Service, Sel(enabled ? "registerAndReturnError:" : "unregisterAndReturnError:"), IntPtr.Zero);

    static IntPtr CreateService()
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(13)) return IntPtr.Zero;

        var bundleId = Send(Send(Cls("NSBundle"), Sel("mainBundle")), Sel("bundleIdentifier"));
        if (bundleId == IntPtr.Zero) return IntPtr.Zero; // запущено через dotnet run, а не из .app

        if (!NativeLibrary.TryLoad(ServiceManagement, out _)) return IntPtr.Zero;

        var cls = Cls("SMAppService");
        return cls == IntPtr.Zero ? IntPtr.Zero : Retain(Send(cls, Sel("mainAppService")));
    }
}
