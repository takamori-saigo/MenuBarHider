namespace MenuBarHider;

/// <summary>
/// Простой лог: в stdout и в ~/Library/Logs/MenuBarHider.log (его видно в Console.app).
/// У .app, запущенного через open, своего терминала нет, а писать, например, на Рабочий стол
/// ему без отдельного разрешения macOS не даст — поэтому именно Library/Logs.
/// </summary>
internal static class Log
{
    static readonly string? FilePath = Environment.GetEnvironmentVariable("MBH_LOG")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Logs", "MenuBarHider.log");

    public static void Write(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss} [MenuBarHider] {message}";
        Console.WriteLine(line);
        if (FilePath == null) return;
        try
        {
            File.AppendAllText(FilePath, line + Environment.NewLine);
        }
        catch
        {
            // лог не должен ронять приложение
        }
    }
}
