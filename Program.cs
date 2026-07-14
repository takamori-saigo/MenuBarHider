using MenuBarHider;
using MenuBarHider.Native;

if (!OperatingSystem.IsMacOS())
{
    Console.Error.WriteLine("MenuBarHider работает только на macOS.");
    return 1;
}

ObjC.LoadAppKit();

// Пул на время настройки; дальше пулы создаёт сам цикл событий NSApplication.
ObjC.Send(ObjC.Send(ObjC.Cls("NSAutoreleasePool"), ObjC.Sel("alloc")), ObjC.Sel("init"));

var app = ObjC.NSApp;
// NSApplicationActivationPolicyAccessory: без иконки в Dock и без своего меню приложения.
ObjC.SendNInt(app, ObjC.Sel("setActivationPolicy:"), 1);

var controller = new StatusBarController();
controller.Start();

ObjC.Send(app, ObjC.Sel("run"));
GC.KeepAlive(controller);
return 0;
