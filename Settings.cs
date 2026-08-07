using static MenuBarHider.Native.ObjC;

namespace MenuBarHider;

/// <summary>Настройки в NSUserDefaults (~/Library/Preferences/&lt;bundle id&gt;.plist).</summary>
internal sealed class Settings
{
    readonly IntPtr _defaults = Send(Cls("NSUserDefaults"), Sel("standardUserDefaults"));

    /// <summary>Были ли иконки спрятаны при выходе.</summary>
    public bool Collapsed
    {
        get => GetBool(_defaults, Sel("boolForKey:"), Str("Collapsed"));
        set => SendBool(_defaults, Sel("setBool:forKey:"), value, Str("Collapsed"));
    }
}
