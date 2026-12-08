# LEGPortViewer

A tray-resident local network and port monitor for Windows, macOS and Linux, built with .NET 10, Avalonia UI and Native AOT.
It lists every listening and established TCP/UDP socket with its owning process, labels well-known services
(`5432 -> PostgreSQL`, `3000 -> Node/React`, `6379 -> Redis`), and lets you copy a URL, open it in the browser or kill the process.

## Features

- System tray icon (original vector artwork) with: Open LEGPortViewer, Pause/Resume Monitoring, Free Memory Now, About & Licenses, Exit.
- Closing the window hides it to the tray; only **Exit** ends the process. It starts hidden in the tray by default; pass `--show` to open the window at launch.
- Instant search by port, PID, process name or service. Filtering edits the existing collection in place.
- Virtualized list with per-row **Copy URL**, **Open in Browser**, **Kill Process** (confirmation + graceful `UnauthorizedAccessException` handling).
- Status bar with live GC heap / working set and an **Open Source Licenses** link.
- Polls every 2 s, and only while the window is visible, so a hidden tray app does no scanning work.

## Memory design

| Area | Technique |
|---|---|
| Windows | `[LibraryImport("iphlpapi.dll")]` `GetExtendedTcpTable` / `GetExtendedUdpTable`, buffers rented from `ArrayPool<byte>` and returned (cleared) in `finally`. |
| Linux | Long-lived handles on `/proc/net/{tcp,tcp6,udp,udp6}` (seek to 0 each poll), one pooled char buffer, `ReadOnlySpan<char>` + `Span<Range>` parsing. No `Substring`/`Split`. Verified allocation-free by a unit test. |
| macOS | `libproc` via `[LibraryImport]` (`proc_listpids`, `proc_pidinfo` with `PROC_PIDLISTFDS` / `PROC_PIDFDSOCKETINFO`): no child process, pooled byte buffers. A legacy `lsof -i -P -n -F pcfnPT` scanner (`MacPortScanner`) remains in the code, unit-tested but not used by `PortScannerFactory`. |
| UI | Rows are reused, diffed on `(Protocol, Port, Pid)`; `ObservableCollection` is edited with insert/move/remove, never cleared per tick. |
| Hide to tray | Rows and caches released, then `LargeObjectHeapCompactionMode.CompactOnce` + `GC.Collect(2, Optimized, blocking: false)`. |
| Lifetime | Everything is `IDisposable`; timers and `CancellationTokenSource` are cancelled/disposed; event handlers are detached on exit. |

Connections that share `(Protocol, Port, Pid)` (for example accepted connections on a server port, or an IPv4+IPv6 dual bind) collapse into one row; `LISTEN` wins.

Linux PID lookup walks `/proc/*/fd` only when a socket with an unknown owner appears. Sockets of other users show PID `-` unless run as root.
macOS `libproc` only reports sockets of processes you can inspect, unless run as root.

## Install

Builds LEGPortViewer from the GitHub source on your machine (Native AOT) and installs it into your user profile; no admin rights needed.
Requires the .NET 10 SDK plus the AOT linker (Linux: `clang zlib1g-dev`; macOS: Xcode command line tools; Windows: VS "Desktop development with C++").

```bash
# Linux / macOS  -> ~/.local/share/LEGPortViewer, symlink in ~/.local/bin
curl -fsSL https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.sh | bash
# build a tag/branch / uninstall:  ... | bash -s -- --ref v1.0.0   |   ... | bash -s -- --uninstall
```

```powershell
# Windows  -> %LOCALAPPDATA%\Programs\LEGPortViewer + Start menu shortcut
irm https://raw.githubusercontent.com/legarza/legportviewer/main/scripts/install.ps1 | iex
```

## Build

Requires the .NET 10 SDK (`global.json` pins 10.0.x).

```bash
dotnet build LEGPortViewer.sln
dotnet test  LEGPortViewer.sln
dotnet run --project src/LEGPortViewer.UI
```

### Native AOT publish

Native AOT needs a platform linker; build on the target OS.

```bash
# Linux  (sudo apt install clang zlib1g-dev)
dotnet publish src/LEGPortViewer.UI -c Release -r linux-x64 -o publish/linux-x64

# macOS  (Xcode command line tools)
dotnet publish src/LEGPortViewer.UI -c Release -r osx-arm64 -o publish/osx-arm64   # or osx-x64

# Windows  (Visual Studio "Desktop development with C++" workload)
dotnet publish src/LEGPortViewer.UI -c Release -r win-x64 -o publish/win-x64
```

`PublishAot` and `InvariantGlobalization` are enabled in the project; bindings are compiled (`AvaloniaUseCompiledBindingsByDefault`).
On Linux the tray icon needs a desktop that implements StatusNotifierItem (GNOME needs the AppIndicator extension).

## Project layout

```
src/LEGPortViewer.Core    scanners, parsers, models, monitor (no UI dependencies)
src/LEGPortViewer.UI      Avalonia MVVM app, tray, dashboard, About window
scripts                   install.sh / install.ps1 (build from source and install)
tests/LEGPortViewer.Tests xUnit tests (Linux zero-allocation scanner test, `ChunkedLineReader`, Windows table / Linux `/proc/net` / macOS libproc and lsof parsers)
```

## License

LEGPortViewer is licensed under the **Apache License 2.0** (`LICENSE`, `NOTICE`).

Third-party components (all permissive: MIT, BSD-3-Clause, Apache-2.0, FreeType License) and their full license texts are listed in
`THIRD-PARTY-NOTICES.txt`. That file, `LICENSE` and `NOTICE` are embedded in the `LEGPortViewer.UI` assembly and shown in
**About & Licenses**, so they travel inside every compiled binary.
No GPL/AGPL/LGPL/SSPL dependency is used, and no third-party fonts or artwork are bundled (the UI uses system fonts; the icon is original XAML geometry).
