using System.Runtime.InteropServices;

namespace MenuBarHider.Native;

/// <summary>
/// Минимальная обёртка над Objective-C runtime. Её хватает, чтобы вызывать AppKit
/// из обычного net8.0 — без Xcode и без workload'а macos.
/// </summary>
internal static class ObjC
{
    const string Lib = "/usr/lib/libobjc.A.dylib";
    const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";

    [DllImport(Lib)] public static extern IntPtr objc_getClass(string name);
    [DllImport(Lib)] public static extern IntPtr sel_registerName(string name);
    [DllImport(Lib)] public static extern IntPtr objc_allocateClassPair(IntPtr superclass, string name, nint extraBytes);
    [DllImport(Lib)] public static extern void objc_registerClassPair(IntPtr cls);
    [DllImport(Lib)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool class_addMethod(IntPtr cls, IntPtr sel, IntPtr imp, string types);

    // objc_msgSend приходится объявлять отдельно под каждую сигнатуру вызова.
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel, IntPtr a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel, IntPtr a, IntPtr b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel, IntPtr a, IntPtr b, IntPtr c);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern IntPtr SendUtf8(IntPtr recv, IntPtr sel, [MarshalAs(UnmanagedType.LPUTF8Str)] string s);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendNInt(IntPtr recv, IntPtr sel, nint a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr SendDouble(IntPtr recv, IntPtr sel, double a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr SendDouble(IntPtr recv, IntPtr sel, double a, double b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendNUInt(IntPtr recv, IntPtr sel, nuint a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendBool(IntPtr recv, IntPtr sel, [MarshalAs(UnmanagedType.I1)] bool a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern nuint GetNUInt(IntPtr recv, IntPtr sel);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern nint GetNInt(IntPtr recv, IntPtr sel);
    [DllImport(Lib, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool GetBool(IntPtr recv, IntPtr sel, IntPtr a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendBool(IntPtr recv, IntPtr sel, [MarshalAs(UnmanagedType.I1)] bool a, IntPtr b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")]
    public static extern IntPtr SendTimer(IntPtr recv, IntPtr sel, double interval, IntPtr target, IntPtr selector, IntPtr userInfo,
                                          [MarshalAs(UnmanagedType.I1)] bool repeats);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern nint GetNInt(IntPtr recv, IntPtr sel, IntPtr a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void SendNInt(IntPtr recv, IntPtr sel, nint a, IntPtr b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr SendWithNInt(IntPtr recv, IntPtr sel, nint a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")]
    public static extern void SendPerformOnMain(IntPtr recv, IntPtr sel, IntPtr selector, IntPtr arg, [MarshalAs(UnmanagedType.I1)] bool wait);

    [StructLayout(LayoutKind.Sequential)]
    public struct CGRect { public double X, Y, Width, Height; }

    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern CGRect GetRect(IntPtr recv, IntPtr sel);
    [DllImport(Lib, EntryPoint = "objc_msgSend_stret")] static extern void GetRectStret(out CGRect ret, IntPtr recv, IntPtr sel);

    [DllImport(AppKit)] public static extern void NSBeep();

    public static IntPtr Sel(string name) => sel_registerName(name);
    public static IntPtr Cls(string name) => objc_getClass(name);
    public static IntPtr Str(string s) => SendUtf8(Cls("NSString"), Sel("stringWithUTF8String:"), s);

    public static string? FromNSString(IntPtr ns) =>
        ns == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(Send(ns, Sel("UTF8String")));

    public static IntPtr Retain(IntPtr obj) => Send(obj, Sel("retain"));
    public static void Release(IntPtr obj) => Send(obj, Sel("release"));

    /// <summary>В консольном приложении AppKit сам не загружен — без этого objc_getClass("NSApplication") вернёт 0.</summary>
    public static void LoadAppKit() => NativeLibrary.Load(AppKit);

    public static IntPtr NSApp => Send(Cls("NSApplication"), Sel("sharedApplication"));

    /// <summary>[obj frame]. На Intel структура из 4 double возвращается через objc_msgSend_stret.</summary>
    public static CGRect Frame(IntPtr obj)
    {
        if (RuntimeInformation.ProcessArchitecture == Architecture.X64)
        {
            GetRectStret(out var rect, obj, Sel("frame"));
            return rect;
        }
        return GetRect(obj, Sel("frame"));
    }
}
