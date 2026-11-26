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
    const nuint RightMouseUpMask = 1 << 4; // NSEventMaskRightMouseUp
    const nuint RightMouseUpType = 4;      // NSEventTypeRightMouseUp
    const nuint ControlKeyFlag = 1 << 18;  // NSEventModifierFlagControl

    static readonly (string Title, int Seconds)[] AutoCollapseOptions =
    [
        ("Выключено", 0),
        ("Через 10 секунд", 10),
        ("Через 30 секунд", 30),
        ("Через минуту", 60),
    ];

    readonly Settings _settings = new();
    NativeHiding? _native;
    IntPtr _toggle;
    IntPtr _separator;
    bool _collapsed;
    IntPtr _toggleFromMenuSel;
    IntPtr _setAutoCollapseSel, _autoCollapseFiredSel;
    IntPtr _autoCollapseTimer;
    IntPtr _toggleLoginSel;

    public void Start()
    {
        var bar = Send(Cls("NSStatusBar"), Sel("systemStatusBar"));

        // Новые элементы macOS ставит левее уже существующих, поэтому точку
        // создаём первой — разделитель окажется слева от неё.
        _toggle = Retain(SendDouble(bar, Sel("statusItemWithLength:"), VariableLength));
        Send(_toggle, Sel("setAutosaveName:"), Str("MenuBarHider.Toggle"));
        _separator = Retain(SendDouble(bar, Sel("statusItemWithLength:"), VariableLength));
        Send(_separator, Sel("setAutosaveName:"), Str("MenuBarHider.Separator"));
        Send(Button(_separator), Sel("setTitle:"), Str("│"));

        var button = Button(_toggle);
        Send(button, Sel("setTarget:"), ActionTarget.Instance);
        Send(button, Sel("setAction:"), ActionTarget.Register("toggleClicked:", _ => OnToggleClicked()));
        SendNUInt(button, Sel("sendActionOn:"), LeftMouseUpMask | RightMouseUpMask);

        _toggleFromMenuSel = ActionTarget.Register("toggleFromMenu:", _ => Toggle());
        _setAutoCollapseSel = ActionTarget.Register("setAutoCollapse:", sender =>
        {
            _settings.AutoCollapseSeconds = (int)GetNInt(sender, Sel("tag"));
            if (!_collapsed) RestartAutoCollapse();
        });
        _autoCollapseFiredSel = ActionTarget.Register("autoCollapseFired:", _ => SetCollapsed(true));
        _toggleLoginSel = ActionTarget.Register("toggleLaunchAtLogin:", _ => LaunchAtLogin.SetEnabled(!LaunchAtLogin.IsEnabled));

        // macOS 27+: растягивание разделителя больше не работает, прячем через систему.
        if (NativeHiding.IsAvailable)
            _native = new NativeHiding(onFailed: () =>
            {
                NSBeep();
                SetCollapsed(false);
            });
        Log.Write($"macOS {Environment.OSVersion.Version}, способ скрытия: " +
                          (_native != null ? "MenuBarClientCore (macOS 27+)" : "растягивание разделителя"));

        var wasCollapsed = _settings.Collapsed;
        SetCollapsed(false);

        // Сразу после запуска элементы ещё не разложены по строке меню и проверка
        // их позиций ненадёжна — поэтому сворачиваем с небольшой задержкой.
        if (wasCollapsed)
            ScheduleOnce(0.5, ActionTarget.Register("restoreCollapsed:", _ => SetCollapsed(true)));
    }

    void OnToggleClicked()
    {
        // Правый клик (или Ctrl + клик) — меню, левый — свернуть/развернуть.
        var ev = Send(NSApp, Sel("currentEvent"));
        if (GetNUInt(ev, Sel("type")) == RightMouseUpType || (GetNUInt(ev, Sel("modifierFlags")) & ControlKeyFlag) != 0)
        {
            ShowMenu();
            return;
        }

        Toggle();
    }

    void Toggle() => SetCollapsed(!_collapsed);

    void SetCollapsed(bool collapse)
    {
        CancelAutoCollapse();

        // Если разделитель стоит правее точки, то, растянувшись, он утащит
        // за край экрана и саму точку — вернуть иконки будет уже нечем.
        if (collapse && !SeparatorIsLeftOfToggle())
        {
            NSBeep();
            return;
        }

        if (_native != null)
        {
            // Разделитель остаётся на месте: прячет сама macOS, а он показывает границу.
            if (collapse && !_native.Hide(SeparatorCenterX()))
            {
                NSBeep();
                return;
            }
            if (!collapse) _native.Show();
        }
        else
        {
            SendDouble(_separator, Sel("setLength:"), collapse ? CollapsedLength : VariableLength);
            Send(Button(_separator), Sel("setTitle:"), Str(collapse ? "" : "│"));
        }

        _collapsed = collapse;
        UpdateToggleIcon();
        _settings.Collapsed = collapse;

        if (!collapse) RestartAutoCollapse();
    }

    void UpdateToggleIcon()
    {
        var button = Button(_toggle);

        // Заполненная точка — иконки видны, пустая — спрятаны.
        var image = Symbol(_collapsed ? "circle" : "circle.fill", 9);
        if (image != IntPtr.Zero)
        {
            Send(button, Sel("setImage:"), image);
            Send(button, Sel("setTitle:"), Str(""));
            return;
        }

        // Фолбэк для macOS 10.15 и старше: SF Symbols там нет.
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

    /// <summary>Иконки правее этой точки остаются видимыми.</summary>
    double SeparatorCenterX()
    {
        var frame = Frame(Send(Button(_separator), Sel("window")));
        return frame.X + frame.Width / 2;
    }

    static void ScheduleOnce(double seconds, IntPtr selector) =>
        SendTimer(Cls("NSTimer"), Sel("scheduledTimerWithTimeInterval:target:selector:userInfo:repeats:"),
                  seconds, ActionTarget.Instance, selector, IntPtr.Zero, false);

    void RestartAutoCollapse()
    {
        CancelAutoCollapse();
        if (_settings.AutoCollapseSeconds <= 0) return;

        // Держим свою ссылку на таймер (retain), чтобы invalidate был безопасен и после срабатывания.
        _autoCollapseTimer = Retain(SendTimer(Cls("NSTimer"), Sel("scheduledTimerWithTimeInterval:target:selector:userInfo:repeats:"),
                                              _settings.AutoCollapseSeconds, ActionTarget.Instance, _autoCollapseFiredSel, IntPtr.Zero, false));
    }

    void CancelAutoCollapse()
    {
        if (_autoCollapseTimer == IntPtr.Zero) return;

        Send(_autoCollapseTimer, Sel("invalidate"));
        Release(_autoCollapseTimer);
        _autoCollapseTimer = IntPtr.Zero;
    }

    void ShowMenu()
    {
        var menu = Send(Send(Cls("NSMenu"), Sel("alloc")), Sel("initWithTitle:"), Str(""));

        AddItem(menu, _collapsed ? "Показать иконки" : "Скрыть иконки", _toggleFromMenuSel);

        var autoMenu = Send(Send(Cls("NSMenu"), Sel("alloc")), Sel("initWithTitle:"), Str(""));
        foreach (var (title, seconds) in AutoCollapseOptions)
            AddItem(autoMenu, title, _setAutoCollapseSel, tag: seconds, on: _settings.AutoCollapseSeconds == seconds);
        var autoItem = AddItem(menu, "Автоскрытие", IntPtr.Zero);
        Send(menu, Sel("setSubmenu:forItem:"), autoMenu, autoItem);
        Release(autoMenu);

        if (LaunchAtLogin.IsSupported)
            AddItem(menu, "Запускать при входе", _toggleLoginSel, on: LaunchAtLogin.IsEnabled);
        else
            AddItem(menu, "Запуск при входе — только из .app", IntPtr.Zero); // без action пункт серый

        Send(menu, Sel("addItem:"), Send(Cls("NSMenuItem"), Sel("separatorItem")));
        AddItem(menu, "Чтобы спрятать иконку: ⌘ + перетащите её левее │", IntPtr.Zero);
        Send(menu, Sel("addItem:"), Send(Cls("NSMenuItem"), Sel("separatorItem")));
        AddItem(menu, "Выход", Sel("terminate:"), "q", target: NSApp);

        // Меню нужно только по правому клику, поэтому подставляем его лишь на время
        // performClick — иначе и левый клик открывал бы меню вместо сворачивания.
        Send(_toggle, Sel("setMenu:"), menu);
        Send(Button(_toggle), Sel("performClick:"), IntPtr.Zero);
        Send(_toggle, Sel("setMenu:"), IntPtr.Zero);
        Release(menu);
    }

    static IntPtr AddItem(IntPtr menu, string title, IntPtr action, string key = "", nint tag = 0, bool on = false, IntPtr target = default)
    {
        var item = Send(Send(Cls("NSMenuItem"), Sel("alloc")), Sel("initWithTitle:action:keyEquivalent:"), Str(title), action, Str(key));
        if (action != IntPtr.Zero)
            Send(item, Sel("setTarget:"), target != IntPtr.Zero ? target : ActionTarget.Instance);
        if (tag != 0)
            SendNInt(item, Sel("setTag:"), tag);
        if (on)
            SendNInt(item, Sel("setState:"), 1); // NSControlStateValueOn — галочка

        Send(menu, Sel("addItem:"), item);
        Release(item); // меню держит свою ссылку
        return item;
    }

    static IntPtr Symbol(string name, double pointSize)
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(11)) return IntPtr.Zero;

        var image = Send(Cls("NSImage"), Sel("imageWithSystemSymbolName:accessibilityDescription:"), Str(name), IntPtr.Zero);
        if (image == IntPtr.Zero) return IntPtr.Zero;

        var config = SendDouble(Cls("NSImageSymbolConfiguration"), Sel("configurationWithPointSize:weight:"), pointSize, 0 /* Regular */);
        var sized = Send(image, Sel("imageWithSymbolConfiguration:"), config);
        if (sized != IntPtr.Zero) image = sized;

        SendBool(image, Sel("setTemplate:"), true); // сама перекрашивается под светлую/тёмную строку меню
        return image;
    }

    static IntPtr Button(IntPtr statusItem) => Send(statusItem, Sel("button"));
}
