using MenuBarHider.Native;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>
/// Где в строке меню стоят иконки других приложений. Читается через Accessibility:
/// у каждого запущенного приложения есть атрибут AXExtrasMenuBar, его дети — иконки.
/// </summary>
internal static class MenuBarInventory
{
    // Без таймаута одно зависшее приложение задерживает чтение на несколько секунд.
    const float MessagingTimeout = 0.2f;

    public readonly record struct Item(string BundleId, double X);

    public static List<Item> Read()
    {
        var result = new List<Item>();
        var ownPid = Environment.ProcessId;

        var apps = Send(Send(Cls("NSWorkspace"), Sel("sharedWorkspace")), Sel("runningApplications"));
        var count = (int)GetNUInt(apps, Sel("count"));
        for (var i = 0; i < count; i++)
        {
            var app = Send(apps, Sel("objectAtIndex:"), i);
            var pid = (int)GetNInt(app, Sel("processIdentifier"));
            var bundleId = FromNSString(Send(app, Sel("bundleIdentifier")));
            if (pid == ownPid || bundleId == null) continue;

            var element = Accessibility.AXUIElementCreateApplication(pid);
            if (element == IntPtr.Zero) continue;
            try
            {
                Accessibility.AXUIElementSetMessagingTimeout(element, MessagingTimeout);
                ReadExtras(element, bundleId, result);
            }
            finally
            {
                Accessibility.CFRelease(element);
            }
        }
        return result;
    }

    static void ReadExtras(IntPtr app, string bundleId, List<Item> result)
    {
        var bar = Accessibility.Copy(app, "AXExtrasMenuBar");
        if (bar == IntPtr.Zero) return;
        try
        {
            var children = Accessibility.Copy(bar, "AXChildren");
            if (children == IntPtr.Zero) return;
            try
            {
                var n = Accessibility.CFArrayGetCount(children);
                for (nint i = 0; i < n; i++)
                {
                    // Координаты Accessibility отсчитываются от верхнего левого угла, а AppKit — от нижнего,
                    // но для X это одно и то же.
                    if (Accessibility.Position(Accessibility.CFArrayGetValueAtIndex(children, i)) is { } point)
                        result.Add(new Item(bundleId, point.X));
                }
            }
            finally
            {
                Accessibility.CFRelease(children);
            }
        }
        finally
        {
            Accessibility.CFRelease(bar);
        }
    }
}
