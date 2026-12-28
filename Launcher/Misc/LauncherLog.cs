using Framework.Logging;

namespace DalaranProxy.Launcher.Misc;

// The launcher logs through the proxy's log, with "Launcher" in the source column.
static class LauncherLog
{
    const string Source = "Launcher";

    public static void Info(string message) => Log.Print(LogType.Server, message, "", Source);
    public static void Debug(string message) => Log.Print(LogType.Debug, message, "", Source);
    public static void Warn(string message) => Log.Print(LogType.Warn, message, "", Source);
    public static void Error(string message) => Log.Print(LogType.Error, message, "", Source);
}
