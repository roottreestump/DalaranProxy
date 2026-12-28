// Copyright (c) Arctium.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// The options of the Arctium launcher (originally command line options), with their original
// names and defaults. DalaranProxy fills them from its config.

namespace DalaranProxy.Launcher;

public enum GameVersion
{
    Retail,
    Classic,
    ClassicEra
}

public sealed class LaunchOptions
{
    // Only Classic (the 3.4.3 client) is supported.
    public GameVersion Version { get; init; } = GameVersion.Classic;
    // Client binary name; null = the default for Version (WowClassic.exe).
    public string GameBinary { get; init; }
    // false = delete the client's Cache folder before launching.
    public bool KeepCache { get; init; } = true;
    // Patch the client to use the static auth seed 179D3DC3235629D07113A9B3867F97A7.
    public bool UseStaticAuthSeed { get; init; }
    // Required for local development without valid certificates.
    public bool DevMode { get; init; } = true;
    // null = the local defaults (Patches.Common).
    public string VersionUrl { get; init; }
    public string CdnsUrl { get; init; }
    public string ProductName { get; init; } = "wow";
    public string CdnRegion { get; init; } = "EU";
    // Allows connection to servers that come with already patched clients.
    public bool SkipConnectionPatching { get; init; }
    // Passed to the client as -config.
    public string GameConfig { get; init; } = "Config.wtf";
    // The proxy's BNet port; the launcher warns when the client's portal doesn't point at it.
    public int? ProxyBnetPort { get; init; }

    public string BinaryName => GameBinary ?? "WowClassic.exe";
    public string ProcessName => Path.GetFileNameWithoutExtension(BinaryName);
}
