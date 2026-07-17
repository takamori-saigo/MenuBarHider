using MenuBarHider.Native;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>
/// Точка в строке меню.
/// </summary>
internal sealed class StatusBarController
{
    const double VariableLength = -1;      // NSVariableStatusItemLength

    const nuint LeftMouseUpMask = 1 << 2;  // NSEventMaskLeftMouseUp

    IntPtr _toggle;
    bool _collapsed;

    public void Start()
    {
        var bar = Send(Cls("NSStatusBar"), Sel("systemStatusBar"));

        _toggle = Retain(SendDouble(bar, Sel("statusItemWithLength:"), VariableLength));

        var button = Button(_toggle);
        Send(button, Sel("setTarget:"), ActionTarget.Instance);
        Send(button, Sel("setAction:"), ActionTarget.Register("toggleClicked:", _ => OnToggleClicked()));
        SendNUInt(button, Sel("sendActionOn:"), LeftMouseUpMask);

        SetCollapsed(false);
    }

    void OnToggleClicked()
    {
        Toggle();
    }

    void Toggle() => SetCollapsed(!_collapsed);

    void SetCollapsed(bool collapse)
    {
        _collapsed = collapse;
        UpdateToggleIcon();
    }

    void UpdateToggleIcon()
    {
        var button = Button(_toggle);
        Send(button, Sel("setTitle:"), Str(_collapsed ? "○" : "●"));
    }

    static IntPtr Button(IntPtr statusItem) => Send(statusItem, Sel("button"));
}
