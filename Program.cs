if (!OperatingSystem.IsMacOS())
{
    Console.Error.WriteLine("MenuBarHider работает только на macOS.");
    return 1;
}

Console.WriteLine("MenuBarHider");
return 0;
