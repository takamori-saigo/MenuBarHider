using MenuBarHider.Native;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>
/// Точка в строке меню.
/// </summary>
internal sealed class StatusBarController
{
    const double VariableLength = -1;      // NSVariableStatusItemLength

    IntPtr _toggle;

    public void Start()
    {
        var bar = Send(Cls("NSStatusBar"), Sel("systemStatusBar"));

        _toggle = Retain(SendDouble(bar, Sel("statusItemWithLength:"), VariableLength));

        Send(Button(_toggle), Sel("setTitle:"), Str("●"));
    }

    static IntPtr Button(IntPtr statusItem) => Send(statusItem, Sel("button"));
}
