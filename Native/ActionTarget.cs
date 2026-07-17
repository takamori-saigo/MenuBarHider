using System.Runtime.InteropServices;
using static MenuBarHider.Native.ObjC;

namespace MenuBarHider.Native;

/// <summary>
/// AppKit сообщает о нажатиях через пару target/action: объект и селектор, который у него вызвать.
/// Здесь в рантайме создаётся класс-наследник NSObject, у которого каждый зарегистрированный
/// селектор ведёт в один C#-трамплин, а тот уже находит нужный обработчик.
/// </summary>
internal static unsafe class ActionTarget
{
    static readonly Dictionary<IntPtr, Action<IntPtr>> Handlers = new();
    static readonly IntPtr Class;

    /// <summary>Экземпляр, который передаётся в setTarget: / NSTimer.</summary>
    public static readonly IntPtr Instance;

    static ActionTarget()
    {
        Class = objc_allocateClassPair(Cls("NSObject"), "MenuBarHiderActionTarget", 0);
        objc_registerClassPair(Class);
        Instance = Send(Send(Class, Sel("alloc")), Sel("init"));
    }

    /// <summary>Добавляет классу метод <paramref name="selector"/> вида "name:" и возвращает его SEL.</summary>
    public static IntPtr Register(string selector, Action<IntPtr> handler)
    {
        var sel = Sel(selector);
        Handlers[sel] = handler;
        // "v@:@" — void, self, _cmd, sender
        class_addMethod(Class, sel, (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)&Trampoline, "v@:@");
        return sel;
    }

    [UnmanagedCallersOnly]
    static void Trampoline(IntPtr self, IntPtr sel, IntPtr sender)
    {
        // Исключение, вылетевшее в нативный код, роняет процесс — ловим всё здесь.
        try
        {
            if (Handlers.TryGetValue(sel, out var handler))
                handler(sender);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
        }
    }
}
