// Copyright (c) Arctium.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace DalaranProxy.Launcher.Patches;

static class Windows
{
    public static byte[] Integrity = { 0xC2, 0x00, 0x00 };
    public static byte[] CertCommonName = { 0xB0, 0x01 };
    public static byte[] CertChain = { 0xB3, 0x01 };

    // Static auth seed (UseStaticAuthSeed); the RIP offset at [3] is filled in at launch.
    public static byte[] AuthSeed = { 0x0F, 0x28, 0x05, 0xEF, 0xBE, 0xAD, 0xDE, 0x0F, 0x11, 0x02, 0xC3 };

    // Registry entry used for -launcherlogin.
    public static byte[] LauncherLogin = Encoding.UTF8.GetBytes(@"Software\Custom Game Server Dev\Battle.net\Launch Options\");
}
