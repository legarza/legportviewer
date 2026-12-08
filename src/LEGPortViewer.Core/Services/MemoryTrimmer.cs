// SPDX-License-Identifier: Apache-2.0
using System.Runtime;
using System.Runtime.InteropServices;

namespace LEGPortViewer.Core.Services;

/// <summary>Controlled heap compaction and native memory return for a long-running tray application.</summary>
public static partial class MemoryTrimmer
{
    /// <summary>
    /// Compacting blocking collection (LOH included), then hands freed pages back to the OS.
    /// Call a moment after the UI released its objects so nothing live still references them.
    /// </summary>
    public static void TrimOnHide()
    {
        CollectCompacting();
        TrimNative();
    }

    /// <summary>Full blocking compacting collection with finalizers drained, used by "Free Memory Now".</summary>
    public static void TrimNow()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        CollectCompacting();
        TrimNative();
    }

    private static void CollectCompacting()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
    }

    /// <summary>Returns native allocator pages (glibc/macOS malloc, Windows working set) to the OS. Best effort.</summary>
    public static void TrimNative()
    {
        try
        {
            if (OperatingSystem.IsLinux())
            {
                malloc_trim(0);
            }
            else if (OperatingSystem.IsMacOS())
            {
                malloc_zone_pressure_relief(IntPtr.Zero, 0);
            }
            else if (OperatingSystem.IsWindows())
            {
                SetProcessWorkingSetSize(GetCurrentProcess(), nuint.MaxValue, nuint.MaxValue);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // e.g. musl libc has no malloc_trim
        }
    }

    [LibraryImport("libc")]
    private static partial int malloc_trim(nuint pad);

    [LibraryImport("libSystem.dylib")]
    private static partial nuint malloc_zone_pressure_relief(IntPtr zone, nuint goal);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessWorkingSetSize(IntPtr process, nuint min, nuint max);
}
