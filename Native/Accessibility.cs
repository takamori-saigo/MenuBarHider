using System.Runtime.InteropServices;

namespace MenuBarHider.Native;

/// <summary>Публичный Accessibility API (HIServices) и пара функций CoreFoundation.</summary>
internal static class Accessibility
{
    const string AppServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
    const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    const int Success = 0;            // kAXErrorSuccess
    const int ValueTypeCGPoint = 1;   // kAXValueCGPointType

    [StructLayout(LayoutKind.Sequential)]
    public struct CGPoint { public double X, Y; }

    [DllImport(AppServices)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool AXIsProcessTrusted();

    [DllImport(AppServices)]
    [return: MarshalAs(UnmanagedType.I1)]
    static extern bool AXIsProcessTrustedWithOptions(IntPtr options);

    [DllImport(AppServices)] public static extern IntPtr AXUIElementCreateApplication(int pid);
    [DllImport(AppServices)] static extern int AXUIElementCopyAttributeValue(IntPtr element, IntPtr attribute, out IntPtr value);
    [DllImport(AppServices)] public static extern int AXUIElementSetMessagingTimeout(IntPtr element, float timeoutInSeconds);

    [DllImport(AppServices)]
    [return: MarshalAs(UnmanagedType.I1)]
    static extern bool AXValueGetValue(IntPtr value, int type, out CGPoint point);

    [DllImport(CoreFoundation)] public static extern void CFRelease(IntPtr cf);
    [DllImport(CoreFoundation)] public static extern nint CFArrayGetCount(IntPtr array);
    [DllImport(CoreFoundation)] public static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, nint index);

    /// <summary>Показывает системный запрос «Разрешить управление компьютером».</summary>
    public static void PromptForTrust()
    {
        // @{ kAXTrustedCheckOptionPrompt: @YES } — CFString/NSString и CFBoolean/NSNumber взаимозаменяемы.
        var cf = NativeLibrary.Load(CoreFoundation);
        var yes = Marshal.ReadIntPtr(NativeLibrary.GetExport(cf, "kCFBooleanTrue"));
        var options = ObjC.Send(ObjC.Cls("NSDictionary"), ObjC.Sel("dictionaryWithObject:forKey:"),
                                yes, ObjC.Str("AXTrustedCheckOptionPrompt"));
        AXIsProcessTrustedWithOptions(options);
    }

    /// <summary>Значение атрибута (+1, освобождать через CFRelease) или 0.</summary>
    public static IntPtr Copy(IntPtr element, string attribute) =>
        AXUIElementCopyAttributeValue(element, ObjC.Str(attribute), out var value) == Success ? value : IntPtr.Zero;

    public static CGPoint? Position(IntPtr element)
    {
        var value = Copy(element, "AXPosition");
        if (value == IntPtr.Zero) return null;
        try
        {
            return AXValueGetValue(value, ValueTypeCGPoint, out var point) ? point : null;
        }
        finally
        {
            CFRelease(value);
        }
    }
}
