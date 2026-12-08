// SPDX-License-Identifier: Apache-2.0
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using LEGPortViewer.Core.Scanning;

namespace LEGPortViewer.Core.Services;

/// <summary>Cheap PID to name lookups through native APIs, avoiding System.Diagnostics.Process objects.</summary>
internal static partial class NativeProcessNames
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    [SupportedOSPlatform("macos")]
    public static unsafe string? MacName(int pid)
    {
        byte* buf = stackalloc byte[256];
        int n = LibprocNative.proc_name(pid, (IntPtr)buf, 256);
        return n > 0 ? System.Text.Encoding.UTF8.GetString(buf, n) : null;
    }

    [SupportedOSPlatform("windows")]
    public static unsafe string? WindowsName(int pid)
    {
        IntPtr h = OpenProcess(ProcessQueryLimitedInformation, 0, (uint)pid);
        if (h == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            char* buf = stackalloc char[1024];
            uint size = 1024;
            if (QueryFullProcessImageNameW(h, 0, buf, ref size) == 0)
            {
                return null;
            }

            return Path.GetFileNameWithoutExtension(new ReadOnlySpan<char>(buf, (int)size)).ToString();
        }
        finally
        {
            CloseHandle(h);
        }
    }

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, int inherit, uint pid);

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static unsafe partial int QueryFullProcessImageNameW(IntPtr h, uint flags, char* name, ref uint size);

    [SupportedOSPlatform("windows")]
    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(IntPtr h);
}
