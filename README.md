<img src="docs/icon.png" alt="DalaranProxy" width="128" align="right">

# DalaranProxy

DalaranProxy lets the World of Warcraft Classic **3.4.3** client play on **3.3.5a** (WotLK) servers. It runs on your
computer between the client and the server, translates between the two protocols, and includes a launcher that starts
and patches the client.

It is developed against [AzerothCore](https://github.com/azerothcore/azerothcore-wotlk). Other 3.3.5a servers, such as
TrinityCore, may work but have not been tested.

| Client | Server |
|--------|--------|
| 3.4.3.54261 | 3.3.5a (12340) |

No other version is supported. DalaranProxy does not include the game client.

DalaranProxy is a fork of [HermesProxy](https://github.com/WowLegacyCore/HermesProxy). See
[Credits and license](#credits-and-license).

> [!WARNING]
> **Playing through DalaranProxy can get you kicked or banned.** It does not answer checks from Warden, the anti-cheat
> system many servers use, and a server may treat it as a modified client. Before you connect, check the server's rules
> or ask its staff. You use DalaranProxy at your own risk: the project and its contributors are not responsible for any
> action taken against your account.

- [Status](#status)
- [Setup](#setup)
- [Build from source](#build-from-source)
- [Reporting bugs and contributing](#reporting-bugs-and-contributing)

## Status

This is an early release, so expect bugs.

Checked in game on AzerothCore (December 2026):
- Logging in and entering the world
- Queueing for, joining and entering a battleground
- Dungeon Finder queue and error messages
- Searching the auction house
- Flights with stops along the way

These checks were made on Linux. On Windows, only starting the client and connecting it to the proxy has been tested,
not a full login.

Known problems:
- **Arenas:** the "players remaining" count shows 0, and the final scoreboard may be wrong.
- **Auction house:** mail with items and notifications still need work.
- **Flight paths:** movement can be jerky.
- **Hunter pets:** pet talent trees don't work.
- **Dungeon Finder:** a specific dungeon is shown as a random one while you queue.

The full list is in [BUGLIST.md](DalaranProxy/BUGLIST.md).

## Setup

You need a WoW Classic 3.4.3.54261 client and an account on a 3.3.5a server.
Download the latest version from [Releases](https://github.com/roottreestump/DalaranProxy/releases) and unpack it, or
[build it from source](#build-from-source).

### 1. Configure

1. In `DalaranProxy.config`, next to the program, set:
   - `ServerAddress`: the server's address, the one you would put in `SET REALMLIST`.
   - `ClientPath`: the client folder that contains `_classic_`. Not needed if you start the client separately.
2. In the client's `_classic_/WTF/Config.wtf`, set the portal to the proxy:
   ```
   SET portal "127.0.0.1"
   ```

Every option is described in `DalaranProxy.config`.

### 2. Start on Windows

Run `DalaranProxy.exe`. Once the proxy is ready, it starts and patches the client. Log in with your account on the
3.3.5a server.

The proxy stops 10 to 20 seconds after you close the client. To keep it running, start it with `--no-launch` and open
the client with `--launch-client`.

### 2. Start on Linux

The proxy runs natively, but the client has to be started by the Windows build under Proton, so get both.

1. Start the proxy from the Linux build:
   ```bash
   ./DalaranProxy --no-launch
   ```
2. In the Windows build's `DalaranProxy.config`, set `ClientPath` as Proton sees it, for example `Z:\home\you\wow`.
3. Add the Windows build's `DalaranProxy.exe` to Steam as a non-Steam game. In its Properties, force a Proton version
   under Compatibility (tested with GE-Proton10-34) and set the launch options to:
   ```
   --launch-client --wait-for-client
   ```
   To save the launcher's output for troubleshooting, add `--set LogFile=Z:/tmp/dalaran.log`.
4. Start it from Steam and log in.

### In game

Keep **Optimize Network for Speed** enabled under System > Network. Otherwise you will be disconnected now and then.

If something goes wrong, see [Reporting bugs](CONTRIBUTING.md#reporting-a-bug).

## Build from source

You need [Git](https://git-scm.com) and the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).
Use a full `git clone`. The build reads its version from the Git history, so it fails in a shallow clone or a
downloaded ZIP.

From the repository folder, for Windows:

```bash
dotnet publish DalaranProxy -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=None -o publish/win-x64
```

For Linux:

```bash
dotnet publish DalaranProxy -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=None -o publish/linux-x64
```

Both commands were tested on Linux, and the Windows one also on Windows. Keep the files in the output folder together:
the program needs `CSV/` and `DalaranProxy.config` next to it.

## Chat commands
DalaranProxy provides some internal chat commands:

| Command                    | Description                                                                  |
|----------------------------|------------------------------------------------------------------------------|
| `!qcomplete <questId>`     | Manually marks a quest as already completed (useful for quest helper addons) |
| `!quncomplete <questId>`   | Unmarks a quest as completed                                                 |

## Command line options

| Option | Description |
|---|---|
| `--config <file>` | Use this config file. Without it, `DalaranProxy.config` is looked up in the current folder, then in the program's folder. If there is none, the defaults are used. |
| `--set <key>=<value>` | Override one config value, for example `--set ServerAddress=logon.example.com`. |
| `--no-launch` | Only run the proxy, without starting the client. |
| `--client-path <folder>` | Start the client from this folder. Overrides `ClientPath`. |
| `--clients <n>` | Have this many clients running once the proxy is up. Overrides `ClientCount`; clients already running count. |
| `--launch-client` | Start one more client and exit, without starting a proxy. |
| `--wait-for-client` | With `--launch-client`: keep running until that client exits. Needed for Steam shortcuts, because Steam closes everything a shortcut started once its program exits. |
| `--dev` | Development mode, see [CONTRIBUTING.md](CONTRIBUTING.md#making-a-change). |

## Several clients or servers

- To play several characters on one server, set `ClientCount`, or start DalaranProxy again while it runs. The second
  start only opens another client for the running proxy.
- To play on several servers at once, set `MultipleProxyInstances` to `true` and start one proxy per server. Each needs
  its own config (`--config`) or `--set` values: `ServerAddress`, `BNetPort`, `RestPort`, `RealmPort`, `InstancePort`,
  and a `GameConfig` whose portal points at its `BNetPort` (`SET portal "127.0.0.1:1120"`).

## Reporting bugs and contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## Credits and license

DalaranProxy is free software under the [GNU General Public License v3](LICENSE), with no warranty.

It contains code from:
- [HermesProxy](https://github.com/WowLegacyCore/HermesProxy) by WowLegacyCore and contributors, and its 3.4.3/3.3.5a
  fork by Ivan (Co0lDoge)
- [CypherCore](https://github.com/CypherCore/CypherCore)
- [CypherCoreClassicWOTLK](https://github.com/RioMcBoo/CypherCoreClassicWOTLK) by RioMcBoo
- [BotFarm](https://github.com/jackpoz/BotFarm) by jackpoz
- [Arctium WoW Launcher](https://github.com/Arctium/WoW-Launcher)

Copyright holders are listed in [AUTHORS](AUTHORS). Components under other licenses, and data the GPL does not cover,
are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

World of Warcraft is a trademark of Blizzard Entertainment, Inc. DalaranProxy is not affiliated with or
endorsed by Blizzard Entertainment.
