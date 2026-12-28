using BNetServer.Networking;
using Framework.Logging;
using Framework.Networking;
using DalaranProxy.World;
using DalaranProxy.World.Server;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BNetServer;
using Framework;
using DalaranProxy.Configuration;

namespace DalaranProxy
{
    partial class Server
    {
        public static void ServerMain(CommandLineArguments args)
        {
            Log.Print(LogType.Server, "Starting DalaranProxy...");
            Log.Print(LogType.Server, $"Version {GetVersionInformation()}");
            Log.Print(LogType.Server, "Free software under the GNU GPLv3, with NO WARRANTY. Based on HermesProxy and CypherCore; see AUTHORS and THIRD_PARTY_NOTICES.md.");
            Log.Start();

            if (Environment.CurrentDirectory != Path.GetDirectoryName(AppContext.BaseDirectory))
            {
                Log.Print(LogType.Storage, "Switching working directory");
                Log.Print(LogType.Storage, $"Old: {Environment.CurrentDirectory}");
                Environment.CurrentDirectory = Path.GetDirectoryName(AppContext.BaseDirectory)!;
                Log.Print(LogType.Storage, $"New: {Environment.CurrentDirectory}");
                Thread.Sleep(TimeSpan.FromSeconds(1));
            }

            ConfigurationParser config;
            try
            {
                config = ConfigurationParser.Load(args.ConfigFileLocation, args.OverwrittenConfigValues);
                Log.Print(LogType.Server, args.ConfigFileLocation != null
                    ? $"Config: {args.ConfigFileLocation}"
                    : $"No {ConfigurationParser.DefaultFileName} found (current or program folder), using the default values.");
            }
            catch (FileNotFoundException)
            {
                Log.Print(LogType.Error, "Config loading failed");
                return;
            }
            if (!Settings.LoadAndVerifyFrom(config))
            {
                Log.Print(LogType.Error, "The verification of the config failed");
                return;
            }
            Log.DebugLogEnabled = Settings.DebugOutput;
            Log.Print(LogType.Debug, "Debug logging enabled");

            if (!AesGcm.IsSupported)
            {
                Log.Print(LogType.Error, "AesGcm is not supported on your platform");
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                {
                    Log.Print(LogType.Error, "Since you are on MacOS, you can install openssl@3 via homebrew");
                    Log.Print(LogType.Error, "Run this:      brew install openssl@3");
                    Log.Print(LogType.Error, "Start DalaranProxy:  DYLD_LIBRARY_PATH=/opt/homebrew/opt/openssl@3/lib ./DalaranProxy");
                }
                return;
            }

            if (!CheckOtherInstance(args))
                return;

            Log.Print(LogType.Server, $"Modern (Client) Build: {Settings.ClientBuild}");
            Log.Print(LogType.Server, $"Legacy (Server) Build: {Settings.ServerBuild}");

            GameData.LoadEverything();

            var bindIp = NetworkUtils.ResolveOrDirectIPv64(Settings.ExternalAddress);
            if (!IPAddress.IsLoopback(bindIp))
                bindIp = IPAddress.Any; // If we are not listening on localhost we have to expose our services

            Log.Print(LogType.Network, $"External IP: {Settings.ExternalAddress}");
            // LoginServiceManager holds our external IPs so that other player can connect to our DalaranProxy instance
            LoginServiceManager.Instance.Initialize();

            // 1. Start the listener for binary bnet RPC service connections
            var bnetSocketServer = StartServer<BnetTcpSession>(new IPEndPoint(bindIp, Settings.BNetPort));

            // 2. Start the listener for http(s) bnet RPC service like auth/"realm" connections
            var restSocketServer = StartServer<BnetRestApiSession>(new IPEndPoint(bindIp, Settings.RestPort));

            // 3. Start the listener for realm connections
            var realmSocketServer = StartServer<RealmSocket>(new IPEndPoint(bindIp, Settings.RealmPort));

            // 4. Start the listener for world connections
            var worldSocketServer = StartServer<WorldSocket>(new IPEndPoint(bindIp, Settings.InstancePort));

            // 5. Start and patch the client, now that it has something to connect to
            if (args.LaunchClient)
                Task.Run(() => ClientLaunch.EnsureClientsRunning(Settings.ClientPath, Settings.ClientCount, Settings.LaunchOptions,
                    countRunning: !Settings.MultipleProxyInstances));

            var checksWithoutClient = 0;
            while (restSocketServer.IsListening || bnetSocketServer.IsListening || realmSocketServer.IsListening || worldSocketServer.IsListening)
            {
                Thread.Sleep(TimeSpan.FromSeconds(10));

                // Two checks in a row, so that restarting the client right away keeps the proxy.
                checksWithoutClient = ClientLaunch.StartedClientsAreGone(Settings.LaunchOptions) ? checksWithoutClient + 1 : 0;
                if (checksWithoutClient >= 2 && IPAddress.IsLoopback(bindIp)) // else other players may be connected
                {
                    Log.Print(LogType.Server, "The client was closed, stopping the proxy.");
                    Log.Stop();
                    Environment.Exit(0);
                }
            }

            Console.WriteLine($"(restSocketServer.IsListening: {restSocketServer.IsListening}");
            Console.WriteLine($"(bnetSocketServer.IsListening: {bnetSocketServer.IsListening}");
            Console.WriteLine($"(realmSocketServer.IsListening: {realmSocketServer.IsListening}");
            Console.WriteLine($"(worldSocketServer.IsListening: {worldSocketServer.IsListening}");
        }

        // Whether to start this proxy, given what already listens on its ports. Without
        // MultipleProxyInstances, a proxy already listening on BNetPort gets another client instead.
        private static bool CheckOtherInstance(CommandLineArguments args)
        {
            var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
            var busy = new[] { ("BNetPort", Settings.BNetPort), ("RestPort", Settings.RestPort), ("RealmPort", Settings.RealmPort), ("InstancePort", Settings.InstancePort) }
                .Where(port => listeners.Any(endPoint => endPoint.Port == port.Item2))
                .ToList();
            if (busy.Count == 0)
                return true;

            if (!Settings.MultipleProxyInstances && busy.Any(port => port.Item1 == "BNetPort"))
            {
                Log.Print(LogType.Server, $"A proxy is already running on BNet port {Settings.BNetPort}, starting another client for it.");
                if (args.LaunchClient)
                    ClientLaunch.LaunchAnother(Settings.ClientPath, Settings.LaunchOptions);
                Log.Stop();
                Environment.Exit(0);
            }

            Log.Print(LogType.Error, $"Already in use: {string.Join(", ", busy.Select(port => $"{port.Item1} {port.Item2}"))}. " +
                (Settings.MultipleProxyInstances
                    ? "Give this proxy instance its own ports in its config or with --set (BNetPort, RestPort, RealmPort, InstancePort)."
                    : "Close what uses them or change the ports."));
            return false;
        }

        private static SocketManager<TSocketType> StartServer<TSocketType>(IPEndPoint bindIp) where TSocketType : ISocket
        {
            var socketManager = new SocketManager<TSocketType>();

            Log.Print(LogType.Server, $"Starting {typeof(TSocketType).Name} service on {bindIp}...");
            if (!socketManager.StartNetwork(bindIp.Address.ToString(), bindIp.Port))
            {
                throw new Exception($"Failed to start {typeof(TSocketType).Name} service");
            }

            Thread.Sleep(50); // Lets wait until the thread has been logged

            return socketManager;
        }

        private static readonly string? _buildTag;
        private static string GetVersionInformation()
        {
            var commitDate = DateTime.Parse(GitVersionInformation.CommitDate, CultureInfo.InvariantCulture).ToUniversalTime();

            string version = $"{commitDate:yyyy-MM-dd} {_buildTag}{GitVersionInformation.MajorMinorPatch}";
            if (GitVersionInformation.CommitsSinceVersionSource != "0")
                version += $"+{GitVersionInformation.CommitsSinceVersionSource}({GitVersionInformation.ShortSha})";
            if (GitVersionInformation.UncommittedChanges != "0")
                version += " dirty";
            return version;
        }
    }
}
