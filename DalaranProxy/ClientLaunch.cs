using System;
using System.Collections.Generic;
using System.IO;
using Framework.Logging;
using DalaranProxy.Launcher;
using DalaranProxy.Configuration;

namespace DalaranProxy
{
    // Starts and patches 3.4.3 clients (see the Launcher project). Never stops a client: clients
    // outlive DalaranProxy, so DalaranProxy can be restarted while they sit at the login screen.
    // Logs with "Launcher" in the source column, like the launcher itself.
    public static class ClientLaunch
    {
        // Starts clients until 'count' are running (for multiboxing; 1 = only if none is running).
        // countRunning = false: start 'count' new ones, as the running ones may belong to other proxy instances.
        public static void EnsureClientsRunning(string clientPath, int count, LaunchOptions options, bool countRunning = true)
        {
            if (!CanLaunch(clientPath))
                return;

            var running = countRunning ? GameLauncher.RunningClientCount(options) : 0;
            if (running >= count)
            {
                Print($"{running} WoW client(s) already running, not launching another one.");
                return;
            }

            // One at a time: each launch patches its client while it unpacks.
            for (var i = running; i < count; i++)
            {
                if (!LaunchOne(clientPath, options))
                    return;
            }
        }

        // Starts one more client, however many are running.
        public static bool LaunchAnother(string clientPath, LaunchOptions options)
        {
            return CanLaunch(clientPath) && LaunchOne(clientPath, options);
        }

        // This process started a client, and no client is running any more.
        public static bool StartedClientsAreGone(LaunchOptions options)
        {
            return GameLauncher.LastClientProcessId != 0 && GameLauncher.RunningClientCount(options) == 0;
        }

        // Waits until the client started last exits. If its process can't be found by id (e.g. under
        // Wine/Proton), waits while any client process is running instead.
        public static void WaitForLastClient(LaunchOptions options)
        {
            var processId = GameLauncher.LastClientProcessId;
            try
            {
                using var client = System.Diagnostics.Process.GetProcessById(processId);
                Print($"Waiting for the client (process {processId}) to exit.");
                client.WaitForExit();
                Print("The client exited.");
                return;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Print($"Client process {processId} not found ({e.GetType().Name}), waiting while {options.ProcessName} processes run.");
            }

            while (GameLauncher.RunningClientCount(options) > 0)
                System.Threading.Thread.Sleep(2000);
            Print("No client running any more.");
        }

        // The Arctium launcher options, under their original names.
        public static LaunchOptions ReadLaunchOptions(ConfigurationParser config)
        {
            var versionUrl = config.GetString("VersionUrl", "");
            var cdnsUrl = config.GetString("CdnsUrl", "");
            var gameBinary = config.GetString("GameBinary", "");
            return new LaunchOptions
            {
                Version = config.GetEnum("Version", GameVersion.Classic),
                GameBinary = gameBinary.Length != 0 ? gameBinary : null,
                KeepCache = config.GetBoolean("KeepCache", true),
                UseStaticAuthSeed = config.GetBoolean("UseStaticAuthSeed", false),
                DevMode = config.GetBoolean("DevMode", true),
                VersionUrl = versionUrl.Length != 0 ? versionUrl : null,
                CdnsUrl = cdnsUrl.Length != 0 ? cdnsUrl : null,
                ProductName = config.GetString("ProductName", "wow"),
                CdnRegion = config.GetString("CdnRegion", "EU"),
                SkipConnectionPatching = config.GetBoolean("SkipConnectionPatching", false),
                GameConfig = config.GetString("GameConfig", "Config.wtf"),
                ProxyBnetPort = config.GetInt("BNetPort", 1119),
            };
        }

        // Reads the launch settings without starting the proxy (--launch-client, --dev).
        public static (string ClientPath, int ClientCount, LaunchOptions Options)? ReadLaunchConfig(string? configFile, Dictionary<string, string> overwrittenConfigValues)
        {
            try
            {
                var config = ConfigurationParser.Load(configFile, overwrittenConfigValues);
                return (config.GetString("ClientPath", ""), config.GetInt("ClientCount", 1), ReadLaunchOptions(config));
            }
            catch (Exception e)
            {
                PrintError($"Can't launch a client, the config could not be read: {e.Message}");
                return null;
            }
        }

        static bool CanLaunch(string clientPath)
        {
            if (!OperatingSystem.IsWindows())
            {
                PrintError("Client launch is only supported on Windows.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(clientPath))
            {
                Print("No ClientPath configured, not launching a client (set ClientPath or use --client-path).");
                return false;
            }

            return true;
        }

        static bool LaunchOne(string clientPath, LaunchOptions options)
        {
            try
            {
                return GameLauncher.Launch(clientPath, options);
            }
            catch (Exception e)
            {
                PrintError($"Client launch failed: {e}");
                return false;
            }
        }

        static void Print(string message) => Log.Print(LogType.Server, message, "", "Launcher");

        static void PrintError(string message) => Log.Print(LogType.Error, message, "", "Launcher");
    }
}
