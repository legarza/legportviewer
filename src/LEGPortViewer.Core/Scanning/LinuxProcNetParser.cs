// SPDX-License-Identifier: Apache-2.0
using System.Buffers.Binary;
using System.Globalization;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Text;

namespace LEGPortViewer.Core.Scanning;

/// <summary>One parsed /proc/net row plus the socket inode used to find the owning PID.</summary>
internal readonly record struct ProcNetRow(PortEntry Entry, long Inode);

/// <summary>
/// Zero-allocation parser for /proc/net/{tcp,tcp6,udp,udp6}. Works on spans only;
/// no Substring or Split is used.
/// </summary>
internal static class LinuxProcNetParser
{
    // Line layout (whitespace separated):
    //  0:sl  1:local_address  2:rem_address  3:st  4:tx:rx  5:tr:tm  6:retrnsmt  7:uid  8:timeout  9:inode
    private const int FieldLocal = 1;
    private const int FieldState = 3;
    private const int FieldInode = 9;
    private const int MinFields = 10;

    public static void ParseAll(
        TextReader reader,
        ChunkedLineReader lines,
        PortProtocol protocol,
        bool isV6,
        List<ProcNetRow> rows)
    {
        lines.Reset();
        bool header = true;
        while (lines.ReadLine(reader))
        {
            if (header)
            {
                header = false;
                continue;
            }

            if (TryParseLine(lines.Current, protocol, isV6, out ProcNetRow row))
            {
                rows.Add(row);
            }
        }
    }

    public static bool TryParseLine(ReadOnlySpan<char> line, PortProtocol protocol, bool isV6, out ProcNetRow row)
    {
        row = default;
        Span<Range> fields = stackalloc Range[MinFields + 4];
        int count = line.Split(fields, ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (count < MinFields)
        {
            return false;
        }

        if (!TryParseEndpoint(line[fields[FieldLocal]], isV6, out NetAddress addr, out ushort port))
        {
            return false;
        }

        if (!byte.TryParse(line[fields[FieldState]], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte st))
        {
            return false;
        }

        if (!long.TryParse(line[fields[FieldInode]], NumberStyles.None, CultureInfo.InvariantCulture, out long inode))
        {
            return false;
        }

        PortState state = protocol == PortProtocol.Tcp ? MapTcpState(st) : PortState.None;
        if (state == PortState.TimeWait)
        {
            return false;
        }

        row = new ProcNetRow(new PortEntry(protocol, port, addr, Pid: 0, state), inode);
        return true;
    }

    /// <summary>Parses "0100007F:1F90" or "000...0001:1F90".</summary>
    internal static bool TryParseEndpoint(ReadOnlySpan<char> text, bool isV6, out NetAddress address, out ushort port)
    {
        address = default;
        port = 0;
        int colon = text.IndexOf(':');
        if (colon <= 0)
        {
            return false;
        }

        ReadOnlySpan<char> addr = text[..colon];
        if (!ushort.TryParse(text[(colon + 1)..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out port))
        {
            return false;
        }

        if (!isV6)
        {
            if (addr.Length != 8 ||
                !uint.TryParse(addr, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint raw))
            {
                return false;
            }

            // /proc prints the in-memory (little-endian) word; reverse to get the numeric address.
            address = NetAddress.FromV4(BinaryPrimitives.ReverseEndianness(raw));
            return true;
        }

        if (addr.Length != 32)
        {
            return false;
        }

        UInt128 value = UInt128.Zero;
        for (int i = 0; i < 4; i++)
        {
            if (!uint.TryParse(addr.Slice(i * 8, 8), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint word))
            {
                return false;
            }

            value = (value << 32) | BinaryPrimitives.ReverseEndianness(word);
        }

        address = new NetAddress(value, true);
        return true;
    }

    internal static PortState MapTcpState(byte st) => st switch
    {
        0x01 => PortState.Established,
        0x02 => PortState.SynSent,
        0x03 => PortState.SynReceived,
        0x04 => PortState.FinWait1,
        0x05 => PortState.FinWait2,
        0x06 => PortState.TimeWait,
        0x07 => PortState.Closed,
        0x08 => PortState.CloseWait,
        0x09 => PortState.LastAck,
        0x0A => PortState.Listen,
        0x0B => PortState.Closing,
        _ => PortState.None,
    };
}
