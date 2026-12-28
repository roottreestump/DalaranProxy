// Copyright (c) Arctium.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Adapted for DalaranProxy: only the WoW Classic 3.4.3.54261 client is supported. The launcher's
// options (LaunchOptions) come from the DalaranProxy config instead of the command line.

using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;

using static DalaranProxy.Launcher.Misc.Helpers;

namespace DalaranProxy.Launcher;

public static class GameLauncher
{
    public static readonly (int Major, int Minor, int Revision, int Build) SupportedClientVersion = (3, 4, 3, 54261);

    public static readonly CancellationTokenSource CancellationTokenSource = new();

    public static int RunningClientCount(LaunchOptions options) => Process.GetProcessesByName(options.ProcessName).Length;

    // Running under Wine/Proton (ntdll exports wine_get_version there). DALARAN_FORCE_WINE_PATH=1
    // takes the Wine launch path anywhere, to test it on Windows.
    internal static readonly bool IsWine = Environment.GetEnvironmentVariable("DALARAN_FORCE_WINE_PATH") == "1" ||
        NativeLibrary.TryLoad("ntdll.dll", out var ntdll) && NativeLibrary.TryGetExport(ntdll, "wine_get_version", out _);

    // Process id of the last client started (0 = none yet).
    public static int LastClientProcessId { get; private set; }

    // gameFolder: the client installation folder (the one containing _classic_, or _classic_ itself).
    // Returns the client binary path, or null (with the reason printed) if no supported client is there.
    public static string FindClient(string gameFolder, LaunchOptions options)
    {
        if (options.Version != GameVersion.Classic)
        {
            PrintError($"Version {options.Version} is not supported, only Classic (3.4.3).");
            return null;
        }

        if (string.IsNullOrWhiteSpace(gameFolder))
        {
            PrintError("No client path configured (ClientPath in the config or --client-path).");
            return null;
        }

        var gameBinaryPath = Path.Combine(gameFolder, "_classic_", options.BinaryName);

        // Also support pointing at the _classic_ folder itself.
        if (!File.Exists(gameBinaryPath))
            gameBinaryPath = Path.Combine(gameFolder, options.BinaryName);

        if (!File.Exists(gameBinaryPath))
        {
            PrintError($"No client found in '{gameFolder}'.");
            return null;
        }

        var version = GetVersionValueFromClient(gameBinaryPath);

        if (version != SupportedClientVersion)
        {
            PrintError($"Client version {version.Major}.{version.Minor}.{version.Revision}.{version.Build} is not supported, " +
                       $"only {SupportedClientVersion.Major}.{SupportedClientVersion.Minor}.{SupportedClientVersion.Revision}.{SupportedClientVersion.Build}.");
            return null;
        }

        // Prefer / instead of \ for the client path.
        return gameBinaryPath.Replace('\\', '/');
    }

    public static bool Launch(string gameFolder, LaunchOptions options)
    {
        var appPath = FindClient(gameFolder, options);

        if (appPath == null || !PrepareGameLaunch(appPath, options))
            return false;

        return LaunchGame(appPath, $"-config {options.GameConfig}", options);
    }

    static bool PrepareGameLaunch(string appPath, LaunchOptions options)
    {
        var gameFolder = Path.GetDirectoryName(appPath);

        // Delete the cache folder unless it should be kept.
        if (!options.KeepCache)
        {
            try
            {
                Directory.Delete($"{gameFolder}/Cache", true);
            }
            catch (Exception)
            {
                // We don't care if it worked.
            }
        }

        var configPath = $"{gameFolder}/WTF/{options.GameConfig}";
        (string IPAddress, string HostName, int Port) portal = new();

        if (File.Exists(configPath))
        {
            portal = ParsePortal(File.ReadAllText(configPath));

            if (options.ProxyBnetPort != null && portal.Port != options.ProxyBnetPort)
                LauncherLog.Warn($"The client portal '{portal.HostName}:{portal.Port}' in {options.GameConfig} doesn't point at this proxy " +
                                 $"(BNet port {options.ProxyBnetPort}); set SET portal \"127.0.0.1:{options.ProxyBnetPort}\" there or use another GameConfig.");
        }

        LauncherLog.Info($"Developer mode: {(options.DevMode ? "Enabled" : "Disabled")}");
        if (IsWine)
            LauncherLog.Info("Running under Wine/Proton.");
        LauncherLog.Info($"Client portal '{portal.HostName}'");

        // Check for a valid certificate when dev mode is disabled.
        if (!options.DevMode)
        {
            try
            {
                using var tcpClient = new TcpClient();
                using var tcpClientTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

                tcpClient.ConnectAsync(portal.HostName, portal.Port, tcpClientTimeout.Token).AsTask().GetAwaiter().GetResult();

                using var sslStream = new SslStream(tcpClient.GetStream(), false,
                    (_, _, _, sslPolicyErrors) =>
                    {
                        // Redirect to the trusted cert warning.
                        if (sslPolicyErrors != SslPolicyErrors.None)
                            throw new AuthenticationException();

                        LauncherLog.Info($"Certificate for server '{portal.HostName}' successfully validated.");

                        return true;
                    },
                    null
                );

                sslStream.AuthenticateAsClient(portal.HostName);
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                PrintError($"{portal.HostName}:{portal.Port} is offline.");
                return false;
            }
            catch (AuthenticationException)
            {
                PrintError($"Server with host name {portal.HostName} does not have a trusted certificate attached. " +
                           "Enable DevMode to connect without one.");
                return false;
            }
        }

        return true;
    }

    static bool LaunchGame(string appPath, string gameCommandLine, LaunchOptions options)
    {
        var clientVersion = GetVersionValueFromClient(appPath);

        // The region and product dependent version url, to check its online status.
        var versionUrl = options.VersionUrl ?? Patches.Common.GetVersionUrl(clientVersion.Build, options.CdnRegion, options.ProductName);

        if (!CheckUrl(versionUrl, fallbackUrl: Patches.Common.GetVersionUrl(clientVersion.Build)).GetAwaiter().GetResult())
            LauncherLog.Warn("Version URL not reachable, continuing anyway...");

        // The client must not reach battle.net; these point at a local CDN (if any).
        versionUrl = options.VersionUrl ?? Patches.Common.GetVersionUrl(clientVersion.Build);
        var cdnsUrl = options.CdnsUrl ?? Patches.Common.CdnsUrl;

        if (!CheckUrl(cdnsUrl, fallbackUrl: Patches.Common.CdnsUrl).GetAwaiter().GetResult())
            LauncherLog.Warn("CDNs URL not reachable, continuing anyway...");

        LauncherLog.Info($"Client path '{appPath}'");

        var startupInfo = new StartupInfo();
        var processInfo = new ProcessInformation();

        try
        {
            LauncherLog.Info("Starting WoW client...");

            var createSuccess = NativeWindows.CreateProcess(null, $"{appPath} {gameCommandLine}", 0, 0, false, 4, 0, new FileInfo(appPath).DirectoryName,
                ref startupInfo, out processInfo);

            // On some systems we have to launch the game with the application name used.
            if (!createSuccess)
                createSuccess = NativeWindows.CreateProcess(appPath, $" {gameCommandLine}", 0, 0, false, 4, 0, null, ref startupInfo, out processInfo);

            // Start process with suspend flags.
            if (createSuccess)
            {
                using var gameAppData = new MemoryStream(File.ReadAllBytes(appPath));

                var memory = new WinMemory(processInfo, gameAppData.Length);

                MemoryBasicInformation mbi;

                if (IsWine)
                {
                    // Wine maps the image when the process is created, so patch while the client is still
                    // suspended. Querying a running client's memory from here interrupts the client, which
                    // deadlocks Wine's exception handling while the client's unpacker single-steps.
                    mbi = new MemoryBasicInformation { BaseAddress = memory.BaseAddress, RegionSize = GetSizeOfImage(gameAppData) };
                    LauncherLog.Debug($"Wine: patching the suspended client (image size 0x{mbi.RegionSize:X}).");
                }
                else
                {
                    // Resume the process to initialize it.
                    NativeWindows.NtResumeProcess(processInfo.ProcessHandle);

                    // Wait for the memory region to be initialized.
                    var waitStart = Stopwatch.StartNew();
                    while (NativeWindows.VirtualQueryEx(processInfo.ProcessHandle, memory.BaseAddress, out mbi, MemoryBasicInformation.Size) == 0 ||
                           mbi.RegionSize <= 0x1000)
                    {
                        if (waitStart.Elapsed > TimeSpan.FromSeconds(60))
                        {
                            PrintError("The client's memory wasn't initialized within 60 seconds.");
                            NativeWindows.TerminateProcess(processInfo.ProcessHandle, 0);
                            return false;
                        }
                    }
                    LauncherLog.Debug($"Client memory ready after {waitStart.ElapsedMilliseconds} ms.");
                }

                if (mbi.BaseAddress != 0)
                {
                    // Under Wine the client is still suspended from its creation.
                    if (!IsWine)
                        NativeWindows.NtSuspendProcess(processInfo.ProcessHandle);

                    // Refresh the client data before patching.
                    memory.RefreshMemoryData((int)gameAppData.Length);

                    // Cached here since the static auth seed is read from the RSA modulus.
                    var modulusOffset = memory.Data.FindPattern(Patterns.Common.CryptoRsaModulus);
                    var patchCertificates = !options.SkipConnectionPatching && options.DevMode;

                    if (patchCertificates)
                    {
                        Task.WaitAll(new[]
                        {
                            memory.QueuePatch(Patterns.Windows.CertChain, Patches.Windows.CertChain, "CertChain", 0, null, continueOnFailure: true),
                            memory.QueuePatch(Patterns.Windows.CertCommonName, Patches.Windows.CertCommonName, "CertCommonName", 5, null, continueOnFailure: true)
                        }, CancellationTokenSource.Token);
                    }

                    // Wait for all direct memory patch tasks to complete,
                    Task.WaitAll(new[]
                    {
                        memory.PatchMemory(Patterns.Common.ConnectToModulus, Patches.Common.RsaModulus, "ConnectTo RsaModulus"),
                        memory.PatchMemory(Patterns.Common.CryptoEdPublicKey, Patches.Common.CryptoEdPublicKey, "GameCrypto Ed25519 PublicKey"),
                        memory.PatchMemory(Patterns.Common.Portal, Patches.Common.Portal, "Login Portal"),
                        memory.PatchMemory(Patterns.Common.VersionUrl.ToPattern(), Encoding.UTF8.GetBytes(versionUrl), "Version URL"),
                        memory.PatchMemory(Patterns.Common.CdnsUrl.ToPattern(), Encoding.UTF8.GetBytes(cdnsUrl), "CDNs URL"),
                        memory.PatchMemory(Patterns.Windows.LauncherLogin, Patches.Windows.LauncherLogin, "Launcher Login Registry")
                    }, CancellationTokenSource.Token);

                    NativeWindows.NtResumeProcess(processInfo.ProcessHandle);

                    WaitForUnpack(ref processInfo, memory, ref mbi, gameAppData, antiCrash: true);

                    if (patchCertificates)
                    {
                        Task.WaitAll(new[]
                        {
                            memory.QueuePatch(Patterns.Windows.CertChain, Patches.Windows.CertChain, "CertChain", continueOnFailure: true),
                            memory.QueuePatch(Patterns.Windows.CertCommonName, Patches.Windows.CertCommonName, "CertCommonName", 5, continueOnFailure: true)
                        }, CancellationTokenSource.Token);

                        // 3.4.3.54261: skip the certificate check.
                        var certBypassPatch = new byte[] { 0xBF, 0x01, 0x00, 0x00, 0x00, 0x90, 0x90 };
                        memory.QueuePatch(0x01F72FDB, certBypassPatch, "CertBypass343");
                    }

                    if (options.UseStaticAuthSeed)
                    {
                        LauncherLog.Warn("Static auth seed used. Be sure that the server you are connecting to supports it.");

                        // Generates a patch for the auth seed so we don't have to update them on each build.
                        var authSeedFunctionOffset = GenerateAuthSeedFunctionPatch(memory, modulusOffset);

                        Task.WaitAll(new[]
                        {
                            memory.QueuePatch(authSeedFunctionOffset, Patches.Windows.AuthSeed, "CustomAuthSeedFunction")
                        }, CancellationTokenSource.Token);
                    }

                    NativeWindows.NtResumeProcess(processInfo.ProcessHandle);

                    if (memory.RemapAndPatch(true))
                    {
                        LauncherLog.Info("Client started. You can login now.");
                        LastClientProcessId = (int)processInfo.ProcessId;

                        return true;
                    }

                    PrintError("Error while launching the client.");

                    NativeWindows.TerminateProcess(processInfo.ProcessHandle, 0);
                }
            }
            else
                PrintError($"Could not start '{appPath}'.");
        }
        // Only exit and do not print any exception messages to the console.
        catch (OperationCanceledException)
        {
            NativeWindows.TerminateProcess(processInfo.ProcessHandle, 0);
        }
        // Just print out the exception we have and kill the game process.
        catch (Exception ex)
        {
            LauncherLog.Error(ex.ToString());

            NativeWindows.TerminateProcess(processInfo.ProcessHandle, 0);
        }
        finally
        {
            NativeWindows.CloseHandle(processInfo.ProcessHandle);
            NativeWindows.CloseHandle(processInfo.ThreadHandle);
        }

        return false;
    }

    static void PrintError(string message)
    {
        LauncherLog.Error(message);
    }

    // SizeOfImage from the client binary's PE header.
    static nint GetSizeOfImage(Stream binary)
    {
        var header = new byte[0x1000];
        binary.Position = 0;
        binary.ReadExactly(header);
        binary.Position = 0;

        var peHeader = BitConverter.ToInt32(header, 0x3C);
        return (nint)BitConverter.ToUInt32(header, peHeader + 0x50);
    }

    static long GenerateAuthSeedFunctionPatch(WinMemory memory, long modulusOffset)
    {
        var authSeedLoadOffset = memory.Data.FindPattern(Patterns.Windows.AuthSeed);

        if (authSeedLoadOffset == 0)
            throw new InvalidDataException("authSeedLoadOffset");

        var leaStartOffset = authSeedLoadOffset + 9;
        var leaValue = Unsafe.ReadUnaligned<int>(ref memory.Data[leaStartOffset + 3]);
        var authSeedWrapperOffset = leaStartOffset + leaValue + 7;
        var jmpValue = Unsafe.ReadUnaligned<uint>(ref memory.Data[authSeedWrapperOffset + 6]);
        var authSeedFunctionOffset = authSeedWrapperOffset + 5 + jmpValue + 5;

        // Write the modulus offset to our custom get seed functions.
        // Resulting static auth seed is: 179D3DC3235629D07113A9B3867F97A7
        Unsafe.WriteUnaligned(ref Patches.Windows.AuthSeed[3], (uint)(modulusOffset - authSeedFunctionOffset - 7));

        return authSeedFunctionOffset;
    }

    static void WaitForUnpack(ref ProcessInformation processInfo, WinMemory memory, ref MemoryBasicInformation mbi, Stream gameAppData, bool antiCrash)
    {
        // Wait for client initialization.
        var initOffset = memory.Read(mbi.BaseAddress, (int)mbi.RegionSize)?.FindPattern(Patterns.Windows.Init) ?? 0;

        while (initOffset == 0)
        {
            initOffset = memory.Read(mbi.BaseAddress, (int)mbi.RegionSize)?.FindPattern(Patterns.Windows.Init) ?? 0;

            LauncherLog.Debug("Waiting for client initialization...");
        }

        initOffset += BitConverter.ToUInt32(memory.Read(initOffset + memory.BaseAddress + 2, 4), 0) + 10;

        while (memory.Read(initOffset + memory.BaseAddress, 1)?[0] == null ||
               memory.Read(initOffset + memory.BaseAddress, 1)?[0] == 0)
            memory.Data = memory.Read(mbi.BaseAddress, (int)mbi.RegionSize);

        if (antiCrash)
            PrepareAntiCrash(memory, ref mbi, ref processInfo);

        memory.RefreshMemoryData((int)mbi.RegionSize);
    }

    static void PrepareAntiCrash(WinMemory memory, ref MemoryBasicInformation mbi, ref ProcessInformation processInfo)
    {
        memory.RefreshMemoryData((int)mbi.RegionSize);

        // Suspend the process and handle the patches.
        NativeWindows.NtSuspendProcess(processInfo.ProcessHandle);

        // Get Integrity check locations
        var integrityOffsets = memory.Data.FindPattern(Patterns.Windows.Integrity, int.MaxValue, (int)mbi.RegionSize).ToArray();

        // Encrypt integrity offsets and patches and add them to the patch list.
        for (var i = 0; i < integrityOffsets.Length; i++)
            memory.QueuePatch(integrityOffsets[i], Patches.Windows.Integrity, $"Integrity{i}");

        // Get Integrity check locations
        var integrityOffsets2 = memory.Data.FindPattern(Patterns.Windows.Integrity2, int.MaxValue, (int)mbi.RegionSize).ToArray();

        // Encrypt integrity offsets and patches and add them to the patch list.
        for (var i = 0; i < integrityOffsets2.Length; i++)
            memory.QueuePatch(integrityOffsets2[i], Patches.Windows.Integrity, $"Integrity{integrityOffsets.Length + i}");

        // Get Remap check locations.
        var remapOffsets = memory.Data.FindPattern(Patterns.Windows.Remap, int.MaxValue, (int)mbi.RegionSize);
        var lastAddress = 0;

        foreach (var a in remapOffsets)
        {
            var instructionStart = (int)a + 4;
            var instructions = new byte[6];

            Buffer.BlockCopy(memory.Data, instructionStart, instructions, 0, 6);

            // Skip unconditional jumps.
            if (WinMemory.IsUnconditionalJump(instructions))
                continue;

            int operandValue;

            if (WinMemory.IsShortJump(instructions))
                operandValue = instructions[1] + 2;
            else if (WinMemory.IsJump(instructions))
                operandValue = BitConverter.ToInt32(instructions, 2) + 6;
            else
                throw new InvalidDataException("Invalid operand value.");

            var jumpToValue = a + operandValue + 4;
            var tempPatches = new ConcurrentDictionary<string, (long, byte[])>();

            // Find all references of real code parts inside the remap check functions.
            Parallel.For(lastAddress, memory.Data.Length, i =>
            {
                if (WinMemory.IsJump(memory.Data, i))
                {
                    var jumpOperand = BitConverter.ToInt32(memory.Data, i + 2);
                    var jumpSize = (int)jumpToValue - i - 6;

                    if (jumpOperand == jumpSize)
                    {
                        // Add 1 because we patch the instruction start.
                        // This results in a shorter overall instruction length.
                        var jumpBytes = new byte[] { 0xE9 }.Concat(BitConverter.GetBytes(jumpSize + 1)).ToArray();

                        tempPatches.TryAdd($"Jump{i}", (i, jumpBytes));
                    }
                }
                else if (WinMemory.IsShortJump(memory.Data, i))
                {
                    var jumpOperand = memory.Data[i + 1];
                    var jumpSize = (int)jumpToValue - i - 2;

                    if (jumpOperand == jumpSize)
                    {
                        // Check for 0x48 here. This is an indicator for the test instructions.
                        // Might need some better checks or future updates.
                        if (memory.Data[i - 3] == 0x48)
                        {
                            var jumpBytes = new byte[] { 0xEB };

                            tempPatches.TryAdd($"ShortJump{i}", (i, jumpBytes));
                        }
                    }
                }
            });

            // Add the remap crash patches to the patch list.
            foreach (var p in tempPatches)
                memory.QueuePatch(p.Value.Item1, p.Value.Item2, p.Key);

            lastAddress = (int)a;
        }
    }
}
