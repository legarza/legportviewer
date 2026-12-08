// SPDX-License-Identifier: Apache-2.0
using System.Buffers.Binary;
using LEGPortViewer.Core.Models;

namespace LEGPortViewer.Core.Scanning;

/// <summary>
/// Parses the raw buffers returned by GetExtendedTcpTable / GetExtendedUdpTable. Pure span code,
/// OS independent so it can be unit tested anywhere.
/// </summary>
internal static class WindowsTableParser
{
    // MIB_TCPROW_OWNER_PID: state, localAddr, localPort, remoteAddr, remotePort, pid
    private const int Tcp4RowSize = 24;
    // MIB_TCP6ROW_OWNER_PID: localAddr[16], scope, localPort, remoteAddr[16], scope, remotePort, state, pid
    private const int Tcp6RowSize = 56;
    // MIB_UDPROW_OWNER_PID: localAddr, localPort, pid
    private const int Udp4RowSize = 12;
    // MIB_UDP6ROW_OWNER_PID: localAddr[16], scope, localPort, pid
    private const int Udp6RowSize = 28;

    public static void ParseTcp4(ReadOnlySpan<byte> table, List<PortEntry> results)
    {
        foreach (ReadOnlySpan<byte> row in Rows(table, Tcp4RowSize))
        {
            uint state = BinaryPrimitives.ReadUInt32LittleEndian(row);
            uint addr = BinaryPrimitives.ReadUInt32BigEndian(row[4..]); // bytes are in network order
            ushort port = PortFromDword(row[8..]);
            int pid = (int)BinaryPrimitives.ReadUInt32LittleEndian(row[20..]);
            Add(results, PortProtocol.Tcp, port, NetAddress.FromV4(addr), pid, MapState(state));
        }
    }

    public static void ParseTcp6(ReadOnlySpan<byte> table, List<PortEntry> results)
    {
        foreach (ReadOnlySpan<byte> row in Rows(table, Tcp6RowSize))
        {
            NetAddress addr = NetAddress.FromV6(row[..16]);
            ushort port = PortFromDword(row[20..]);
            uint state = BinaryPrimitives.ReadUInt32LittleEndian(row[48..]);
            int pid = (int)BinaryPrimitives.ReadUInt32LittleEndian(row[52..]);
            Add(results, PortProtocol.Tcp, port, addr, pid, MapState(state));
        }
    }

    public static void ParseUdp4(ReadOnlySpan<byte> table, List<PortEntry> results)
    {
        foreach (ReadOnlySpan<byte> row in Rows(table, Udp4RowSize))
        {
            uint addr = BinaryPrimitives.ReadUInt32BigEndian(row);
            ushort port = PortFromDword(row[4..]);
            int pid = (int)BinaryPrimitives.ReadUInt32LittleEndian(row[8..]);
            Add(results, PortProtocol.Udp, port, NetAddress.FromV4(addr), pid, PortState.None);
        }
    }

    public static void ParseUdp6(ReadOnlySpan<byte> table, List<PortEntry> results)
    {
        foreach (ReadOnlySpan<byte> row in Rows(table, Udp6RowSize))
        {
            NetAddress addr = NetAddress.FromV6(row[..16]);
            ushort port = PortFromDword(row[20..]);
            int pid = (int)BinaryPrimitives.ReadUInt32LittleEndian(row[24..]);
            Add(results, PortProtocol.Udp, port, addr, pid, PortState.None);
        }
    }

    private static void Add(List<PortEntry> results, PortProtocol proto, ushort port, NetAddress addr, int pid, PortState state)
    {
        if (state == PortState.TimeWait)
        {
            return;
        }

        results.Add(new PortEntry(proto, port, addr, pid, state));
    }

    /// <summary>Ports are stored in network byte order in the low 16 bits of a DWORD.</summary>
    private static ushort PortFromDword(ReadOnlySpan<byte> dword) => BinaryPrimitives.ReadUInt16BigEndian(dword);

    internal static PortState MapState(uint s) => s switch
    {
        1 or 12 => PortState.Closed,
        2 => PortState.Listen,
        3 => PortState.SynSent,
        4 => PortState.SynReceived,
        5 => PortState.Established,
        6 => PortState.FinWait1,
        7 => PortState.FinWait2,
        8 => PortState.CloseWait,
        9 => PortState.Closing,
        10 => PortState.LastAck,
        11 => PortState.TimeWait,
        _ => PortState.None,
    };

    private static RowEnumerable Rows(ReadOnlySpan<byte> table, int rowSize)
    {
        if (table.Length < 4)
        {
            return new RowEnumerable(default, rowSize, 0);
        }

        int count = (int)BinaryPrimitives.ReadUInt32LittleEndian(table);
        ReadOnlySpan<byte> body = table[4..];
        count = Math.Min(count, body.Length / rowSize);
        return new RowEnumerable(body, rowSize, count);
    }

    private readonly ref struct RowEnumerable
    {
        private readonly ReadOnlySpan<byte> _body;
        private readonly int _rowSize;
        private readonly int _count;

        public RowEnumerable(ReadOnlySpan<byte> body, int rowSize, int count)
        {
            _body = body;
            _rowSize = rowSize;
            _count = count;
        }

        public Enumerator GetEnumerator() => new(_body, _rowSize, _count);
    }

    private ref struct Enumerator
    {
        private readonly ReadOnlySpan<byte> _body;
        private readonly int _rowSize;
        private readonly int _count;
        private int _i;

        public Enumerator(ReadOnlySpan<byte> body, int rowSize, int count)
        {
            _body = body;
            _rowSize = rowSize;
            _count = count;
            _i = -1;
        }

        public readonly ReadOnlySpan<byte> Current => _body.Slice(_i * _rowSize, _rowSize);

        public bool MoveNext() => ++_i < _count;
    }
}
