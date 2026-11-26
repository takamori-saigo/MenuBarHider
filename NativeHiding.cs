using System.Runtime.InteropServices;
using MenuBarHider.Native;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>
/// Скрытие на macOS 27+. Там строка меню больше не раздвигается из-за одного широкого
/// элемента — слишком широкий элемент macOS просто выкидывает, и старый трюк с растягиванием
/// разделителя ничего не прячет.
///
/// Вместо этого используется закрытый фреймворк MenuBarClientCore (на нём работает режим
/// экзамена): ему передаётся список приложений, чьи иконки оставить, остальные macOS прячет сама
/// и перестраивает строку меню. Скрытие держится, пока жив объект-«assertion» или процесс.
/// Тот же способ использует Hidden Bar (dwarvesf/hidden, #360).
///
/// Ограничения:
///  • прятать можно только приложение целиком, а не отдельную его иконку;
///  • системные элементы (часы, Пункт управления и т. п.) остаются всегда;
///  • чтобы узнать, где стоят чужие иконки, нужно разрешение «Универсальный доступ»;
///  • само приложение должно быть .app в /Applications — иначе macOS прячет и нашу точку.
/// </summary>
internal sealed unsafe class NativeHiding
{
    const string FrameworkPath = "/System/Library/PrivateFrameworks/MenuBarClientCore.framework/MenuBarClientCore";
    const string ConfigurationClass = "MBAssessmentModeConfiguration";
    const string AssertionClass = "MBAssessmentModeAssertion";

    // Номера системных элементов, которые остаются видимыми; Hidden Bar оставляет 0..63.
    const int SystemItemCount = 64;

    static readonly IntPtr CompletionBlock = Block.CreateGlobal(&OnActivated, "v16@?0@8");

    readonly IntPtr _activatedSel;
    readonly Action _onFailed;
    IntPtr _pending;   // assertion, который ещё активируется
    IntPtr _active;    // assertion, который сейчас прячет иконки
    bool _wantHidden;

    public static bool IsAvailable { get; } = CheckAvailable();

    public NativeHiding(Action onFailed)
    {
        _onFailed = onFailed;
        _activatedSel = ActionTarget.Register("nativeHidingActivated:", OnActivatedOnMainThread);
    }

    /// <summary>
    /// Прячет иконки всех приложений, у которых ни одна иконка не стоит правее <paramref name="boundaryX"/>.
    /// Возвращает false, если спрятать нельзя (причина пишется в лог).
    /// </summary>
    public bool Hide(double boundaryX)
    {
        var ownBundleId = FromNSString(Send(Send(Cls("NSBundle"), Sel("mainBundle")), Sel("bundleIdentifier")));
        var bundlePath = FromNSString(Send(Send(Cls("NSBundle"), Sel("mainBundle")), Sel("bundlePath"))) ?? "";
        if (ownBundleId == null || !bundlePath.StartsWith("/Applications/", StringComparison.Ordinal))
        {
            Log("на macOS 27 прятать иконки можно только из MenuBarHider.app в /Applications " +
                "(иначе macOS спрячет и саму точку). Запусти ./run-app.sh");
            return false;
        }

        if (!Accessibility.AXIsProcessTrusted())
        {
            Log("нет разрешения «Универсальный доступ»: Системные настройки → Конфиденциальность и безопасность → Универсальный доступ → MenuBarHider");
            Accessibility.PromptForTrust();
            return false;
        }

        var items = MenuBarInventory.Read();
        var visible = new HashSet<string>(StringComparer.Ordinal) { ownBundleId };
        foreach (var item in items)
            if (item.X >= boundaryX)
                visible.Add(item.BundleId);

        var hidden = items.Select(i => i.BundleId).Where(b => !visible.Contains(b)).Distinct().ToList();
        Log($"иконок в строке меню: {items.Count}; оставляю: {string.Join(", ", visible)}; прячу: {string.Join(", ", hidden)}");

        Show(); // старое скрытие (если было) заменяется новым
        _wantHidden = Activate(visible);
        return _wantHidden;
    }

    public void Show()
    {
        _wantHidden = false;
        if (_active == IntPtr.Zero) return;

        Send(_active, Sel("invalidate"));
        Release(_active);
        _active = IntPtr.Zero;
    }

    bool Activate(IEnumerable<string> allowedBundles)
    {
        var systemItems = Send(Send(Cls("NSMutableArray"), Sel("alloc")), Sel("init"));
        for (var i = 0; i < SystemItemCount; i++)
            Send(systemItems, Sel("addObject:"), SendWithNInt(Cls("NSNumber"), Sel("numberWithInteger:"), i));

        var bundles = Send(Send(Cls("NSMutableArray"), Sel("alloc")), Sel("init"));
        foreach (var bundle in allowedBundles)
            Send(bundles, Sel("addObject:"), Str(bundle));

        var configuration = Send(Send(Cls(ConfigurationClass), Sel("alloc")),
                                 Sel("initWithAllowedSystemItems:allowedBundleIdentifiers:"), systemItems, bundles);
        Release(systemItems);
        Release(bundles);

        if (_pending != IntPtr.Zero) Release(_pending); // ответ на прошлый запрос будет проигнорирован
        _pending = Send(Send(Cls(AssertionClass), Sel("alloc")), Sel("init"));
        if (configuration == IntPtr.Zero || _pending == IntPtr.Zero)
        {
            Log("не удалось создать конфигурацию MenuBarClientCore");
            Release(configuration);
            Release(_pending);
            _pending = IntPtr.Zero;
            return false;
        }

        Send(_pending, Sel("activateWithConfiguration:completionHandler:"), configuration, CompletionBlock);
        Release(configuration);
        return true;
    }

    // Вызывается фреймворком на произвольном потоке — переносим в главный.
    [UnmanagedCallersOnly]
    static void OnActivated(IntPtr block, IntPtr error)
    {
        try
        {
            // performSelectorOnMainThread сам удерживает error до вызова.
            SendPerformOnMain(ActionTarget.Instance, Sel("performSelectorOnMainThread:withObject:waitUntilDone:"),
                              Sel("nativeHidingActivated:"), error, false);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
        }
    }

    void OnActivatedOnMainThread(IntPtr error)
    {
        var assertion = _pending;
        _pending = IntPtr.Zero;
        if (assertion == IntPtr.Zero) return;

        if (error != IntPtr.Zero)
        {
            Log("macOS отказал: " + FromNSString(Send(error, Sel("localizedDescription"))));
            Release(assertion);
            _onFailed();
            return;
        }

        if (!_wantHidden)
        {
            // Пока шла активация, пользователь уже нажал «показать».
            Send(assertion, Sel("invalidate"));
            Release(assertion);
            return;
        }

        _active = assertion;
        Log("иконки спрятаны");
    }

    static bool CheckAvailable()
    {
        if (!OperatingSystem.IsMacOSVersionAtLeast(27)) return false;
        if (!NativeLibrary.TryLoad(FrameworkPath, out _)) return false;

        var configuration = Cls(ConfigurationClass);
        var assertion = Cls(AssertionClass);
        return configuration != IntPtr.Zero && assertion != IntPtr.Zero
            && InstancesRespond(configuration, "initWithAllowedSystemItems:allowedBundleIdentifiers:")
            && InstancesRespond(assertion, "activateWithConfiguration:completionHandler:")
            && InstancesRespond(assertion, "invalidate");
    }

    static bool InstancesRespond(IntPtr cls, string selector) =>
        (Send(cls, Sel("instancesRespondToSelector:"), Sel(selector)).ToInt64() & 0xFF) != 0;

    static void Log(string message) => MenuBarHider.Log.Write(message);
}
