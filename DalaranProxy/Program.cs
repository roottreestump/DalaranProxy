using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Parsing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Framework.Logging;
using DalaranProxy.Configuration;

namespace DalaranProxy;

public class Program
{
    // No "Press enter to close" (--launch-client that worked).
    static bool _closeQuietly;

    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

        // Every mode logs (the client launcher too, also with --launch-client and --dev).
        Log.Start();

        // A failed Trace.Assert is logged instead of ending the process.
        System.Diagnostics.Trace.Listeners.Clear();
        System.Diagnostics.Trace.Listeners.Add(new LogTraceListener());

        var commandTree = new RootCommand("DalaranProxy: play on a 3.3.5a (WotLK) server with the 3.4.3 Classic client. " +
            "GPLv3, no warranty; based on HermesProxy and CypherCore (see AUTHORS, THIRD_PARTY_NOTICES.md)")
        {
            CommandLineArgumentsTemplate.ConfigFileLocation,
            CommandLineArgumentsTemplate.OverwrittenConfigValues,
            CommandLineArgumentsTemplate.NoLaunch,
            CommandLineArgumentsTemplate.ClientPath,
            CommandLineArgumentsTemplate.ClientCount,
            CommandLineArgumentsTemplate.LaunchOneClient,
            CommandLineArgumentsTemplate.WaitForClient,
            CommandLineArgumentsTemplate.Dev,
        };

        var parser = new CommandLineBuilder(commandTree)
            .UseDefaults()
            .Build();

        commandTree.SetHandler((ctx) =>
        {
            var result = ctx.ParseResult;
            var overwrittenConfigValues = ParseMultiArgument(result.GetValueForOption(CommandLineArgumentsTemplate.OverwrittenConfigValues));
            var clientPath = result.GetValueForOption(CommandLineArgumentsTemplate.ClientPath);
            if (clientPath != null)
                overwrittenConfigValues["ClientPath"] = clientPath;
            var clientCount = result.GetValueForOption(CommandLineArgumentsTemplate.ClientCount);
            if (clientCount != null)
                overwrittenConfigValues["ClientCount"] = clientCount.Value.ToString();

            var givenConfigFile = result.GetValueForOption(CommandLineArgumentsTemplate.ConfigFileLocation);
            var configFile = ConfigurationParser.FindConfigFile(givenConfigFile);
            StartLogFile(configFile, overwrittenConfigValues);

            if (result.GetValueForOption(CommandLineArgumentsTemplate.LaunchOneClient))
            {
                Log.DebugLogEnabled = true; // as in the proxy: the launcher's step by step output
                var launchConfig = ClientLaunch.ReadLaunchConfig(configFile, overwrittenConfigValues);
                ctx.ExitCode = launchConfig != null && ClientLaunch.LaunchAnother(launchConfig.Value.ClientPath, launchConfig.Value.Options) ? 0 : 1;
                if (ctx.ExitCode == 0 && result.GetValueForOption(CommandLineArgumentsTemplate.WaitForClient))
                    ClientLaunch.WaitForLastClient(launchConfig!.Value.Options);
                Log.Stop(); // print what is queued before exiting
                _closeQuietly = ctx.ExitCode == 0; // e.g. a Steam shortcut: don't wait for Enter
                return;
            }
            var launchClient = !result.GetValueForOption(CommandLineArgumentsTemplate.NoLaunch);

            if (result.GetValueForOption(CommandLineArgumentsTemplate.Dev))
            {
                var proxyArgs = args.Where(arg => !CommandLineArgumentsTemplate.Dev.HasAlias(arg)).ToArray();
                // The proxy runs from a copy of the build; point it at the config found here.
                if (givenConfigFile == null && configFile != null)
                    proxyArgs = proxyArgs.Concat(new[] { "--config", configFile }).ToArray();
                ctx.ExitCode = DevSupervisor.Run(proxyArgs, configFile, overwrittenConfigValues, launchClient);
                return;
            }

            var commandLineArguments = new CommandLineArguments
            {
                ConfigFileLocation = configFile,
                OverwrittenConfigValues = overwrittenConfigValues,
                LaunchClient = launchClient,
            };
            Server.ServerMain(commandLineArguments);
        });

        int exitCode = 1;
        try
        {
             exitCode = parser.Invoke(args);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Error occured: {e}");
        }

        if (!_closeQuietly && OsSpecific.AreWeInOurOwnConsole())
        {
            // If we would exit immediately the console would close and the user cannot read the error
            // The delay is there if for some reason STDIN is already closed
            const int ConsoleCloseDelaySeconds = 3;
            Thread.Sleep(TimeSpan.FromSeconds(ConsoleCloseDelaySeconds));

            Console.WriteLine("Press enter to close");
            Console.ReadLine();
        }

        return exitCode;
    }

    // LogFile (config or --set): also write the log to this file, in every mode.
    private static void StartLogFile(string? configFile, Dictionary<string, string> overwrittenConfigValues)
    {
        try
        {
            var logFile = ConfigurationParser.Load(configFile, overwrittenConfigValues).GetString("LogFile", "");
            if (logFile.Length != 0)
                Log.SetFile(logFile);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Can't open the log file: {e.Message}");
        }
    }

    private static Dictionary<string, string> ParseMultiArgument(string[]? multiArgs)
    {
        if (multiArgs == null)
            return new Dictionary<string, string>();

        var result = new Dictionary<string, string>();
        foreach (var arg in multiArgs)
        {
            var keyValue = arg.Split('=', 2);
            if (keyValue.Length != 2)
                throw new Exception($"Invalid argument '{arg}'");
            result[keyValue[0]] = keyValue[1];
        }
        return result;
    }

    public static class CommandLineArgumentsTemplate
    {
        public static readonly Option<string?> ConfigFileLocation = new(
            name: "--config",
            description: "The config file that will be used",
            isDefault: true, // Must be set so parseArgument can return default value
            parseArgument: result =>
            {
                if (result.Tokens.Count == 0)
                    return null; // look for DalaranProxy.config (ConfigurationParser.FindConfigFile)

                string? filePath = result.Tokens.Single().Value;
                if (!File.Exists(filePath))
                {
                    result.ErrorMessage = $"Error: config file '{filePath}' does not exist";
                    return null;
                }

                // Full path: the proxy changes its working directory before loading the config.
                return Path.GetFullPath(filePath);
            });
        public static readonly Option<string[]> OverwrittenConfigValues = new(
            name: "--set",
            description: "Overwrites a specific config value. Example: --set ServerAddress=logon.example.com"
            );
        public static readonly Option<bool> NoLaunch = new(
            name: "--no-launch",
            description: "Only run the proxy, don't start the WoW client"
            );
        public static readonly Option<string?> ClientPath = new(
            name: "--client-path",
            description: "Folder of the 3.4.3 client to start (overrides ClientPath in the config)"
            );
        public static readonly Option<int?> ClientCount = new(
            name: "--clients",
            description: "How many clients to have running once the proxy is up, for multiboxing (overrides ClientCount in the config)"
            );
        public static readonly Option<bool> LaunchOneClient = new(
            name: "--launch-client",
            description: "Start one more client (even if others are running) and exit, without starting the proxy"
            );
        public static readonly Option<bool> WaitForClient = new(
            name: "--wait-for-client",
            description: "With --launch-client: keep running until that client exits (for Steam/Proton shortcuts, " +
                         "which close everything they started once the started program exits)"
            );
        public static readonly Option<bool> Dev = new(
            name: "--dev",
            description: "Development mode: run the proxy as a restartable child process (R = rebuild + restart, S = restart, C = another client, Q = quit); clients keep running"
            );
    }
}

public class CommandLineArguments
{
    public string? ConfigFileLocation { init; get; }
    public Dictionary<string, string> OverwrittenConfigValues { init; get; }
    public bool LaunchClient { init; get; } = true;
}

internal static class OsSpecific
{
    /// Checks whenever or not we are in our own console
    /// For example on Windows you can just double click the exe which spawns a new Console Window Host
    public static bool AreWeInOurOwnConsole()
    {
        try
        {
#if _WINDOWS
            var consoleWindowHandle = GetConsoleWindow();
            GetWindowThreadProcessId(consoleWindowHandle, out var consoleWindowProcess);
            var weAreTheOwner = (consoleWindowProcess == Environment.ProcessId);
            return weAreTheOwner;
#else
            return true;
#endif
        }
        catch
        {
            return false;
        }
    }

#if _WINDOWS
    [DllImport("kernel32.dll")]
    static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll", SetLastError=true)]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
#endif
}

// Trace.Assert checks were compiled out on Windows for a long time (DefineConstants dropped TRACE), so
// some of them don't hold; log each failing one once with its stack instead of killing every session.
sealed class LogTraceListener : System.Diagnostics.TraceListener
{
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _seen = new();

    public override void Write(string? message) { }
    public override void WriteLine(string? message) { }

    public override void Fail(string? message, string? detailMessage)
    {
        var stack = Environment.StackTrace;
        if (_seen.TryAdd(stack, true))
            Log.Print(LogType.Error, $"Assertion failed: {message} {detailMessage}\n{stack}");
    }
}
