using System.Runtime.InteropServices;

namespace MenuBarHider.Native;

/// <summary>
/// Минимальная обёртка над Objective-C runtime. Её хватает, чтобы вызывать AppKit
/// из обычного net8.0 — без Xcode и без workload'а macos.
/// </summary>
internal static class ObjC
{
    const string Lib = "/usr/lib/libobjc.A.dylib";

    [DllImport(Lib)] public static extern IntPtr objc_getClass(string name);
    [DllImport(Lib)] public static extern IntPtr sel_registerName(string name);

    // objc_msgSend приходится объявлять отдельно под каждую сигнатуру вызова.
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel, IntPtr a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel, IntPtr a, IntPtr b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr recv, IntPtr sel, IntPtr a, IntPtr b, IntPtr c);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] static extern IntPtr SendUtf8(IntPtr recv, IntPtr sel, [MarshalAs(UnmanagedType.LPUTF8Str)] string s);

    public static IntPtr Sel(string name) => sel_registerName(name);
    public static IntPtr Cls(string name) => objc_getClass(name);
    public static IntPtr Str(string s) => SendUtf8(Cls("NSString"), Sel("stringWithUTF8String:"), s);
}
