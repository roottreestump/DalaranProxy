using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using DalaranProxy.Configuration;

namespace DalaranProxy
{
    // --dev: keeps the client running while the proxy is rebuilt and restarted.
    //
    // The proxy runs as a child process from a copy of the build output, so nothing in the
    // project's bin folder is locked by it. Commands (keys, or lines when stdin is redirected):
    //   R  rebuild into a fresh folder, then restart the proxy (keeps the old one on build errors)
    //   S  restart the proxy from the current build
    //   C  launch another client (multiboxing)
    //   Q  stop the proxy and quit (the client keeps running)
    // Clients (ClientCount of them) are launched once, after the first proxy is listening.
    // Note: an IDE build into bin still fails while this supervisor runs from bin; use R.
    public static class DevSupervisor
    {
        static readonly string ShadowRoot = Path.Combine(Path.GetTempPath(), "DalaranProxyDev");
        static readonly object Lock = new();

        static Process _proxy;
        static string _proxyDir;
        static int _runCounter;
        static string[] _proxyArgs;
        static IntPtr _job;

        public static int Run(string[] proxyArgs, string? configFile, Dictionary<string, string> overwrittenConfigValues, bool launchClient)
        {
            _proxyArgs = proxyArgs.Concat(new[] { "--no-launch" }).ToArray();
            _job = CreateKillOnCloseJob();

            Directory.CreateDirectory(ShadowRoot);
            CleanupOldRuns(keep: null);

            Print($"Dev mode. R = rebuild + restart, S = restart, C = another client, Q = quit. Proxy copies live in {ShadowRoot}");

            var firstDir = NextRunDir();
            CopyDirectory(AppContext.BaseDirectory, firstDir);
            StartProxy(firstDir);

            if (launchClient)
                Task.Run(() => LaunchClientWhenProxyIsUp(firstDir, configFile, overwrittenConfigValues));

            Console.CancelKeyPress += (_, _) => StopProxy();
            AppDomain.CurrentDomain.ProcessExit += (_, _) => StopProxy();

            while (true)
            {
                var command = ReadCommand();
                if (command == null || command == 'q')
                    break;

                if (command == 'r')
                    Rebuild();
                else if (command == 'c')
                {
                    var launchConfig = ClientLaunch.ReadLaunchConfig(configFile, overwrittenConfigValues);
                    if (launchConfig != null)
                        Task.Run(() => ClientLaunch.LaunchAnother(launchConfig.Value.ClientPath, launchConfig.Value.Options));
                }
                else if (command == 's')
                {
                    lock (Lock)
                    {
                        StopProxy();
                        StartProxy(_proxyDir);
                    }
                }
            }

            StopProxy();
            Print("Proxy stopped. The client (if any) keeps running.");
            return 0;
        }

        static char? ReadCommand()
        {
            if (Console.IsInputRedirected)
            {
                var line = Console.ReadLine();
                if (line == null)
                    return null;
                // A UTF-8 byte order mark may precede the first line written to a pipe.
                line = line.Trim().TrimStart('﻿').ToLowerInvariant();
                return line.Length > 0 ? line[0] : ' ';
            }

            return char.ToLowerInvariant(Console.ReadKey(intercept: true).KeyChar);
        }

        static void Rebuild()
        {
            var project = FindProjectFile();
            if (project == null)
            {
                Print("DalaranProxy.csproj not found above the build folder, can't rebuild (S restarts the current build).", ConsoleColor.Red);
                return;
            }

            var configuration = new DirectoryInfo(AppContext.BaseDirectory).Name;
            if (configuration != "Debug" && configuration != "Release")
                configuration = "Debug";

            var outputDir = NextRunDir();
            Print($"Building {project} ({configuration})...");

            var build = Process.Start(new ProcessStartInfo("dotnet", $"build \"{project}\" -c {configuration} -o \"{outputDir}\" --nologo -v quiet -clp:ErrorsOnly")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            var output = build.StandardOutput.ReadToEndAsync();
            var errors = build.StandardError.ReadToEndAsync();
            build.WaitForExit();

            if (build.ExitCode != 0)
            {
                Console.WriteLine(output.Result);
                Console.WriteLine(errors.Result);
                Print("Build failed, the running proxy is unchanged.", ConsoleColor.Red);
                TryDeleteDirectory(outputDir);
                return;
            }

            lock (Lock)
            {
                StopProxy();
                StartProxy(outputDir);
            }
            CleanupOldRuns(keep: outputDir);
        }

        static void StartProxy(string dir)
        {
            var startInfo = new ProcessStartInfo(Path.Combine(dir, OperatingSystem.IsWindows() ? "DalaranProxy.exe" : "DalaranProxy"))
            {
                UseShellExecute = false,
                WorkingDirectory = dir,
                // Keep the proxy off our console input, so keys reach the supervisor only.
                RedirectStandardInput = true,
            };
            foreach (var arg in _proxyArgs)
                startInfo.ArgumentList.Add(arg);

            var proxy = Process.Start(startInfo)!;
            proxy.EnableRaisingEvents = true;
            proxy.Exited += (_, _) =>
            {
                // Only report exits we didn't cause.
                if (_proxy == proxy)
                    Print($"Proxy exited by itself (code {proxy.ExitCode}). R = rebuild + restart, S = restart.", ConsoleColor.Red);
            };
            _proxy = proxy;
            _proxyDir = dir;
            if (_job != IntPtr.Zero)
                AssignProcessToJobObject(_job, _proxy.Handle);

            Print($"Proxy started (pid {_proxy.Id}) from {dir}");
        }

        static void StopProxy()
        {
            var proxy = _proxy;
            if (proxy == null)
                return;

            _proxy = null;
            try
            {
                if (!proxy.HasExited)
                {
                    proxy.Kill(entireProcessTree: true);
                    const int ProxyExitTimeoutMs = 10000;
                    proxy.WaitForExit(ProxyExitTimeoutMs);
                }
            }
            catch (InvalidOperationException)
            {
                // Already gone.
            }
        }

        static void LaunchClientWhenProxyIsUp(string proxyDir, string? configFile, Dictionary<string, string> overwrittenConfigValues)
        {
            ConfigurationParser config;
            try
            {
                config = ConfigurationParser.Load(configFile, overwrittenConfigValues);
            }
            catch (Exception e)
            {
                Print($"Not launching the client, the config could not be read: {e.Message}", ConsoleColor.Red);
                return;
            }
            const int DefaultBnetPort = 1119;
            const int MaxListenPolls = 120;
            const int ListenPollIntervalMs = 500;

            var bnetPort = config.GetInt("BNetPort", DefaultBnetPort);

            // Loading game data takes a while; wait until the login service listens. (Checked without
            // connecting, which the proxy would log as a failed TLS handshake.)
            for (var i = 0; i < MaxListenPolls; i++)
            {
                if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endPoint => endPoint.Port == bnetPort))
                    break;
                Thread.Sleep(ListenPollIntervalMs);
            }

            ClientLaunch.EnsureClientsRunning(config.GetString("ClientPath", ""), config.GetInt("ClientCount", 1), ClientLaunch.ReadLaunchOptions(config));
        }

        static string? FindProjectFile()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                var project = Path.Combine(dir.FullName, "DalaranProxy.csproj");
                if (File.Exists(project))
                    return project;
            }
            return null;
        }

        static string NextRunDir()
        {
            return Path.Combine(ShadowRoot, $"{Environment.ProcessId}-{++_runCounter}");
        }

        // Removes the copies of earlier runs (and of previous supervisor sessions).
        static void CleanupOldRuns(string? keep)
        {
            foreach (var dir in Directory.GetDirectories(ShadowRoot))
            {
                if (dir != keep && dir != _proxyDir)
                    TryDeleteDirectory(dir);
            }
        }

        static void TryDeleteDirectory(string dir)
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch (Exception)
            {
                // Still in use (e.g. a proxy from another supervisor); try again next time.
            }
        }

        static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            foreach (var dir in Directory.GetDirectories(source))
            {
                // Logs written by earlier runs aren't part of the build.
                if (Path.GetFileName(dir) == "PacketsLog")
                    continue;
                CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
            }
        }

        static void Print(string message, ConsoleColor color = ConsoleColor.Cyan)
        {
            Console.ForegroundColor = color;
            Console.WriteLine($"[Dev] {message}");
            Console.ResetColor();
        }

        // A job that kills the proxy when the supervisor goes away, even if it is killed itself.
        static IntPtr CreateKillOnCloseJob()
        {
            if (!OperatingSystem.IsWindows())
                return IntPtr.Zero;

            var job = CreateJobObject(IntPtr.Zero, null);
            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            var length = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(info, buffer, false);
                SetInformationJobObject(job, JobObjectExtendedLimitInformation, buffer, (uint)length);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return job;
        }

        const int JobObjectExtendedLimitInformation = 9;
        const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string? lpName);

        [DllImport("kernel32.dll")]
        static extern bool SetInformationJobObject(IntPtr hJob, int infoType, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll")]
        static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);
    }
}
