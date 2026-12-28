# Third-party notices

DalaranProxy is licensed under the GNU GPL version 3 (see `LICENSE`; copyright holders in `AUTHORS`).
It includes or ships with the following components under other licenses.

| Component | Where | License |
|---|---|---|
| [Arctium WoW Launcher](https://github.com/Arctium/WoW-Launcher) | `Launcher/` (adapted) | MIT |
| zlib C# port 1.2.5, based on [zlib](https://zlib.net) | `Framework/IO/Zlib/` | zlib license |
| [Chaos.NaCl](https://github.com/CodesInChaos/Chaos.NaCl) | `Framework/Cryptography/Ed25519/` | Public domain |
| [Sharp3D.Math](https://github.com/tengge1/sharp3d.math) (mirror), © 2003-2004 Eran Kampf | `Framework/GameMath/` (adapted by CypherCore) | LGPL 2.1 or later, used here under GPL 3 |
| [BotFarm](https://github.com/jackpoz/BotFarm) | Parts of the 3.3.5a login code | GPL 2, see [BotFarm](#botfarm) |
| [TrinityCore](https://github.com/TrinityCore/TrinityCore) test certificate | `DalaranProxy/BNetServer.pfx` | GPL 2 or later |
| [Google.Protobuf](https://github.com/protocolbuffers/protobuf) | NuGet package, shipped with binaries | BSD 3-Clause |
| System.CommandLine, System.Configuration.ConfigurationManager, Microsoft.CSharp, System.Runtime.CompilerServices.Unsafe | NuGet packages, shipped with binaries | MIT |
| [.NET runtime](https://github.com/dotnet/runtime) | Included in self-contained builds | MIT, with its own [third-party notices](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT) |

---

## Arctium WoW Launcher

Source: https://github.com/Arctium/WoW-Launcher. Adapted for DalaranProxy (only the 3.4.3 client;
options read from the DalaranProxy config). The original license is also kept in `Launcher/LICENSE`.

```
MIT License

Copyright (c) 2021-2023 Arctium

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## zlib C# port

The files in `Framework/IO/Zlib/` are from the zlib C# port (version 1.2.5, 2011, "Copyright (C)
2007-2011 by the Authors. No rights reserved."), a port of zlib by Jean-loup Gailly and Mark Adler.
They came into this code base through CypherCore. zlib's license:

```
Copyright (C) 1995-2010 Jean-loup Gailly and Mark Adler

This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:

1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```

## BotFarm

Source: https://github.com/jackpoz/BotFarm, by jackpoz and contributors. These files contain BotFarm code, which came
into this code base through HermesProxy:

- `Framework/Cryptography/ARC4.cs`
- `Framework/Cryptography/HashHelper.cs`
- `Framework/Util/Extensions.cs` (parts)
- `DalaranProxy/Auth/AuthClient.cs` (parts)
- `DalaranProxy/World/Client/LegacyWorldCrypt.cs` (parts)

BotFarm is published with the GNU GPL version 2, included here as `docs/licenses/BotFarm-GPL-2.0.txt`
(`BotFarm-GPL-2.0.txt` in builds). Its repository does not say whether later versions of the GPL may be used, and its
authors have not been asked. The rest of DalaranProxy is under GPL version 3.

## Chaos.NaCl

C# port by Christian Winnerlein (CodesInChaos), released into the public domain. It is based on public domain code by
Daniel J. Bernstein (Ref10 from SUPERCOP).

## Google.Protobuf

```
Copyright 2008 Google Inc.  All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

    * Redistributions of source code must retain the above copyright
notice, this list of conditions and the following disclaimer.
    * Redistributions in binary form must reproduce the above
copyright notice, this list of conditions and the following disclaimer
in the documentation and/or other materials provided with the
distribution.
    * Neither the name of Google Inc. nor the names of its
contributors may be used to endorse or promote products derived from
this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## .NET packages

System.CommandLine, System.Configuration.ConfigurationManager, Microsoft.CSharp,
System.Runtime.CompilerServices.Unsafe and the .NET runtime:

```
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

---

## Not covered by these licenses

The generated Battle.net protocol classes in `Framework/Proto/` and the data in `DalaranProxy/CSV/`
are derived from the World of Warcraft game client. They are not covered by the GPL or any of the
licenses above; World of Warcraft is a trademark of Blizzard Entertainment, Inc. DalaranProxy is not
affiliated with or endorsed by Blizzard Entertainment.
