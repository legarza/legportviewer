// SPDX-License-Identifier: Apache-2.0
using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using LEGPortViewer.Core.Models;

namespace LEGPortViewer.Core.Scanning;

/// <summary>macOS scanner using libproc directly (no child process): proc_listpids, PROC_PIDLISTFDS, PROC_PIDFDSOCKETINFO.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacLibprocScanner : IPortScanner
{
    private const int ProcAllPids = 1;
    private const int ProcPidListFds = 1;
    private const int ProcPidFdSocketInfo = 3;
    private const uint FdTypeSocket = 2;
    private const int FdInfoSize = 8;

    private readonly byte[] _socketInfo = new byte[1024];
    private bool _disposed;

    public ValueTask ScanAsync(List<PortEntry> results, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        results.Clear();

        int bytes = LibprocNative.proc_listpids(ProcAllPids, 0, IntPtr.Zero, 0);
        if (bytes <= 0)
        {
            return ValueTask.CompletedTask;
        }

        byte[] pidBuf = ArrayPool<byte>.Shared.Rent(bytes + 64 * sizeof(int));
        byte[] fdBuf = ArrayPool<byte>.Shared.Rent(16 * 1024);
        try
        {
            int got = ListPids(pidBuf);
            ReadOnlySpan<int> pids = MemoryMarshal.Cast<byte, int>(pidBuf.AsSpan(0, got - got % sizeof(int)));
            foreach (int pid in pids)
            {
                if (pid <= 0)
                {
                    continue;
                }

                cancellationToken.ThrowIfCancellationRequested();
                ScanPid(pid, ref fdBuf, results);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(pidBuf);
            ArrayPool<byte>.Shared.Return(fdBuf);
        }

        return ValueTask.CompletedTask;
    }

    private static unsafe int ListPids(byte[] buffer)
    {
        fixed (byte* p = buffer)
        {
            int n = LibprocNative.proc_listpids(ProcAllPids, 0, (IntPtr)p, buffer.Length);
            return n < 0 ? 0 : n;
        }
    }

    private unsafe void ScanPid(int pid, ref byte[] fdBuf, List<PortEntry> results)
    {
        int size;
        while (true)
        {
            fixed (byte* p = fdBuf)
            {
                size = LibprocNative.proc_pidinfo(pid, ProcPidListFds, 0, (IntPtr)p, fdBuf.Length);
            }

            if (size <= 0)
            {
                return; // not inspectable (other user) or gone
            }

            if (size < fdBuf.Length)
            {
                break;
            }

            // buffer may be too small: grow and retry
            ArrayPool<byte>.Shared.Return(fdBuf);
            fdBuf = ArrayPool<byte>.Shared.Rent(fdBuf.Length * 2);
        }

        int count = size / FdInfoSize;
        for (int i = 0; i < count; i++)
        {
            int fd = BitConverter.ToInt32(fdBuf, i * FdInfoSize);
            uint type = BitConverter.ToUInt32(fdBuf, i * FdInfoSize + 4);
            if (type != FdTypeSocket)
            {
                continue;
            }

            int n;
            fixed (byte* s = _socketInfo)
            {
                n = LibprocNative.proc_pidfdinfo(pid, fd, ProcPidFdSocketInfo, (IntPtr)s, _socketInfo.Length);
            }

            if (n >= MacLibprocParser.MinSize && MacLibprocParser.TryParse(_socketInfo.AsSpan(0, n), pid, out PortEntry entry))
            {
                results.Add(entry);
            }
        }
    }

    public void Dispose() => _disposed = true;
}

[SupportedOSPlatform("macos")]
internal static partial class LibprocNative
{
    [LibraryImport("libproc")]
    internal static partial int proc_listpids(uint type, uint typeinfo, IntPtr buffer, int bufferSize);

    [LibraryImport("libproc")]
    internal static partial int proc_pidinfo(int pid, int flavor, ulong arg, IntPtr buffer, int bufferSize);

    [LibraryImport("libproc")]
    internal static partial int proc_pidfdinfo(int pid, int fd, int flavor, IntPtr buffer, int bufferSize);

    [LibraryImport("libproc")]
    internal static partial int proc_name(int pid, IntPtr buffer, uint bufferSize);
}
