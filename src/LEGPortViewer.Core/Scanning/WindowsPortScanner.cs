// SPDX-License-Identifier: Apache-2.0
using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using LEGPortViewer.Core.Models;

namespace LEGPortViewer.Core.Scanning;

/// <summary>Windows scanner built on iphlpapi GetExtendedTcpTable / GetExtendedUdpTable.</summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsPortScanner : IPortScanner
{
    private const int AfInet = 2;
    private const int AfInet6 = 23;
    private const int TcpTableOwnerPidAll = 5;
    private const int UdpTableOwnerPid = 1;
    private const uint ErrorInsufficientBuffer = 122;

    private bool _disposed;

    public ValueTask ScanAsync(List<PortEntry> results, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        results.Clear();
        Query(isTcp: true, AfInet, results);
        Query(isTcp: true, AfInet6, results);
        Query(isTcp: false, AfInet, results);
        Query(isTcp: false, AfInet6, results);
        return ValueTask.CompletedTask;
    }

    private static void Query(bool isTcp, int family, List<PortEntry> results)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(32 * 1024);
        try
        {
            while (true)
            {
                int size = buffer.Length;
                uint rc = isTcp
                    ? GetExtendedTcpTable(buffer, ref size, false, family, TcpTableOwnerPidAll, 0)
                    : GetExtendedUdpTable(buffer, ref size, false, family, UdpTableOwnerPid, 0);

                if (rc == 0)
                {
                    ReadOnlySpan<byte> table = buffer.AsSpan(0, size);
                    if (isTcp)
                    {
                        if (family == AfInet) WindowsTableParser.ParseTcp4(table, results);
                        else WindowsTableParser.ParseTcp6(table, results);
                    }
                    else
                    {
                        if (family == AfInet) WindowsTableParser.ParseUdp4(table, results);
                        else WindowsTableParser.ParseUdp6(table, results);
                    }

                    return;
                }

                if (rc != ErrorInsufficientBuffer)
                {
                    return;
                }

                // Grow: return the small buffer and rent one that fits the size the OS asked for.
                ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                buffer = ArrayPool<byte>.Shared.Rent(size + 4096);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetExtendedTcpTable(
        [Out] byte[] pTcpTable, ref int pdwSize, [MarshalAs(UnmanagedType.Bool)] bool bOrder, int ulAf, int tableClass, uint reserved);

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetExtendedUdpTable(
        [Out] byte[] pUdpTable, ref int pdwSize, [MarshalAs(UnmanagedType.Bool)] bool bOrder, int ulAf, int tableClass, uint reserved);

    public void Dispose() => _disposed = true;
}
