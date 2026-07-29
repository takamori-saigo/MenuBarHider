using MenuBarHider.Native;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>
/// Две иконки в строке меню:
///   ● — переключатель (справа);
///   │ — разделитель (слева от точки).
/// Всё, что пользователь перетащил (⌘ + перетаскивание) левее разделителя, прячется:
/// разделитель растягивается до 10 000 pt и выталкивает эти иконки за край экрана.
/// </summary>
internal sealed class StatusBarController
{
    const double VariableLength = -1;      // NSVariableStatusItemLength
    const double CollapsedLength = 10_000;

    const nuint LeftMouseUpMask = 1 << 2;  // NSEventMaskLeftMouseUp

    IntPtr _toggle;
    IntPtr _separator;
    bool _collapsed;

    public void Start()
    {
        var bar = Send(Cls("NSStatusBar"), Sel("systemStatusBar"));

        // Новые элементы macOS ставит левее уже существующих, поэтому точку
        // создаём первой — разделитель окажется слева от неё.
        _toggle = Retain(SendDouble(bar, Sel("statusItemWithLength:"), VariableLength));
        Send(_toggle, Sel("setAutosaveName:"), Str("MenuBarHider.Toggle"));
        _separator = Retain(SendDouble(bar, Sel("statusItemWithLength:"), VariableLength));
        Send(_separator, Sel("setAutosaveName:"), Str("MenuBarHider.Separator"));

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
        // Если разделитель стоит правее точки, то, растянувшись, он утащит
        // за край экрана и саму точку — вернуть иконки будет уже нечем.
        if (collapse && !SeparatorIsLeftOfToggle())
        {
            NSBeep();
            return;
        }

        _collapsed = collapse;
        SendDouble(_separator, Sel("setLength:"), collapse ? CollapsedLength : VariableLength);
        Send(Button(_separator), Sel("setTitle:"), Str(collapse ? "" : "│"));
        UpdateToggleIcon();
    }

    void UpdateToggleIcon()
    {
        var button = Button(_toggle);
        Send(button, Sel("setTitle:"), Str(_collapsed ? "○" : "●"));
    }

    bool SeparatorIsLeftOfToggle()
    {
        var separatorWindow = Send(Button(_separator), Sel("window"));
        var toggleWindow = Send(Button(_toggle), Sel("window"));
        if (separatorWindow == IntPtr.Zero || toggleWindow == IntPtr.Zero)
            return false; // элемент не отображается (например, не влез из-за «чёлки»)

        return Frame(separatorWindow).X < Frame(toggleWindow).X;
    }

    static IntPtr Button(IntPtr statusItem) => Send(statusItem, Sel("button"));
}
