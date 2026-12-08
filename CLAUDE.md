# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

Requires .NET 10 SDK (`global.json` pins 10.0.100, rollForward latestFeature).

```bash
dotnet build LEGPortViewer.sln
dotnet test  LEGPortViewer.sln
dotnet test  --filter "FullyQualifiedName~LinuxProcNetParserTests"          # one test class
dotnet test  --filter "FullyQualifiedName~ClassName.MethodName"             # one test
dotnet run --project src/LEGPortViewer.UI
```

Native AOT publish (build on target OS; needs platform linker, e.g. `clang zlib1g-dev` on Linux):

```bash
dotnet publish src/LEGPortViewer.UI -c Release -r linux-x64 -o publish/linux-x64   # also osx-arm64, osx-x64, win-x64
```

No lint config.

## Architecture

Tray-resident port monitor (Avalonia 12, CommunityToolkit.Mvvm, xUnit). Two projects:

- `src/LEGPortViewer.Core`: no UI deps. `IsAotCompatible`, `AllowUnsafeBlocks`; internals visible to the test project.
  - `Scanning/`: `IPortScanner.ScanAsync(List<PortEntry>, ct)` clears and refills a caller-owned list. `PortScannerFactory` picks per-OS impl. Each OS has scanner (I/O) + separate parser (pure, unit-tested): Windows `iphlpapi` P/Invoke (`LibraryImport`), Linux `/proc/net/{tcp,tcp6,udp,udp6}`, macOS `libproc` P/Invoke (`MacLibprocScanner`: `proc_listpids`/`proc_pidinfo`, no child process). `MacPortScanner` + `MacLsofParser` (`lsof -i -P -n -F pcfnPT`) is a legacy path not wired into the factory, still unit-tested.
  - `Services/PortMonitor`: `PeriodicTimer` loop; reuses one snapshot list; `SnapshotReady` callback is awaited before next scan, and the list is only valid during the callback.
  - `Text/ChunkedLineReader`: shared reusable-buffer line reader (used by the legacy lsof path).
- `src/LEGPortViewer.UI` (assembly name `LEGPortViewer`): MVVM views/viewmodels, `DialogService`, tray, About window. LICENSE/NOTICE/THIRD-PARTY-NOTICES.txt from repo root are embedded resources shown in About; keep them in sync with dependency changes.

## Constraints that shape code

- Allocation-free hot path is a design goal: Linux parsing uses `ReadOnlySpan<char>`/`Span<Range>`, pooled buffers, long-lived `/proc` handles (seek to 0 each poll). No `Substring`/`Split`. A unit test (`LinuxScannerIntegrationTests`) verifies zero allocation; don't break it.
- Rows are diffed on `(Protocol, Port, Pid)` and the `ObservableCollection` is edited in place (insert/move/remove), never cleared per tick. Entries sharing that key collapse to one row; `LISTEN` wins.
- Polling runs only while the window is visible. Hiding to tray releases rows/caches and triggers LOH compaction + non-blocking GC. Close hides; only tray Exit ends process.
- Native AOT + compiled bindings (`AvaloniaUseCompiledBindingsByDefault`): no reflection-based bindings, no runtime codegen; keep trimmer/AOT-safe. Use `[LibraryImport]`, not `[DllImport]`.
- Everything owning timers/CTS/handles is `IDisposable`; cancel/dispose and detach handlers on exit.
- Dependencies must stay permissive-licensed (no GPL/AGPL/LGPL/SSPL); source files carry `// SPDX-License-Identifier: Apache-2.0`.
- Linux: PID of other users' sockets unknown (`-`) unless root; unknown owners resolved by walking `/proc/*/fd` lazily. Tray needs StatusNotifierItem.
