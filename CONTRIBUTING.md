# Contributing

Bug reports and pull requests are welcome.

## Reporting a bug

Check [BUGLIST.md](DalaranProxy/BUGLIST.md) first, then open an issue with:

- What happened, what you expected, and the steps to reproduce it.
- The version line that DalaranProxy prints when it starts.
- The server you play on, such as AzerothCore, and its version if you know it.
- The proxy's console output around the problem. Set `LogFile` in `DalaranProxy.config` to save it, and
  `DebugOutput` to `true` for more detail. Remove your account name before posting it.

A packet capture helps with most protocol bugs. Set `PacketsLog` to `true` and reproduce the problem. The files are
saved in the `PacketsLog` folder. **Captures contain your account name, chat and whispers, so don't attach one to a
public issue.** Say that you have one instead.

## Making a change

1. Build the project as described in the [README](README.md#build-from-source).
2. Run `dotnet run --project DalaranProxy -- --dev` while you work. Press `R` to rebuild and restart the proxy, `S` to
   restart it, `C` to start another client (Windows only) and `Q` to quit.
3. Keep each pull request to one fix or feature.
4. There are no automated tests. Say in the pull request what you checked in game, and on which server.

Where things are:

| Folder | Contents |
|---|---|
| `DalaranProxy/World/Client` | Talks to the 3.3.5a server |
| `DalaranProxy/World/Server` | Talks to the 3.4.3 client |
| `DalaranProxy/BnetServer`, `DalaranProxy/Auth` | Login on the client and server side |
| `Launcher` | Starts and patches the client |
| `Framework` | Shared networking, cryptography and utilities |

[docs/UpdateObject.md](docs/UpdateObject.md) explains the 3.4.3 object update packet.

Keep comments short, and use them for reasons the code doesn't show.

## Code from other projects

Contributions are accepted under the [GPL version 3](LICENSE). If you copy or adapt code:

- Check that its license allows use under GPL version 3. Code from websites and tutorials usually has no such license.
- Keep its copyright notice.
- Add the project to [AUTHORS](AUTHORS), or to [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) if it is under another
  license.
- Name the source in the pull request.
