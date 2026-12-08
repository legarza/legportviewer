// SPDX-License-Identifier: Apache-2.0
using System.Buffers.Binary;
using LEGPortViewer.Core.Models;

namespace LEGPortViewer.Core.Scanning;

/// <summary>
/// Decodes the macOS <c>struct socket_fdinfo</c> returned by <c>proc_pidfdinfo(PROC_PIDFDSOCKETINFO)</c>
/// (24-byte proc_fileinfo followed by socket_info). Offsets are relative to the start of socket_fdinfo.
/// </summary>
internal static class MacLibprocParser
{
    internal const int MinSize = 348;

    private const int OffProtocol = 180;   // soi_protocol
    private const int OffFamily = 184;     // soi_family
    private const int OffKind = 256;       // soi_kind
    private const int OffLPort = 268;      // soi_proto.pri_in.insi_lport (network order)
    private const int OffVFlag = 288;      // insi_vflag
    private const int OffLAddr = 312;      // insi_laddr (16 bytes)
    private const int OffTcpState = 344;   // soi_proto.pri_tcp.tcpsi_state

    private const int KindIn = 1;
    private const int KindTcp = 2;
    private const int IpprotoTcp = 6;
    private const int IpprotoUdp = 17;
    private const byte VFlagV4 = 1;
    private const byte VFlagV6 = 2;

    public static bool TryParse(ReadOnlySpan<byte> info, int pid, out PortEntry entry)
    {
        entry = default;
        if (info.Length < MinSize)
        {
            return false;
        }

        int kind = BinaryPrimitives.ReadInt32LittleEndian(info[OffKind..]);
        int proto = BinaryPrimitives.ReadInt32LittleEndian(info[OffProtocol..]);
        int family = BinaryPrimitives.ReadInt32LittleEndian(info[OffFamily..]);
        if (kind is not (KindIn or KindTcp) || family is not (2 or 30))
        {
            return false;
        }

        PortProtocol protocol;
        if (proto == IpprotoTcp)
        {
            protocol = PortProtocol.Tcp;
        }
        else if (proto == IpprotoUdp)
        {
            protocol = PortProtocol.Udp;
        }
        else
        {
            return false;
        }

        ushort port = BinaryPrimitives.ReverseEndianness((ushort)BinaryPrimitives.ReadInt32LittleEndian(info[OffLPort..]));
        if (port == 0)
        {
            return false;
        }

        byte vflag = info[OffVFlag];
        NetAddress address;
        if ((vflag & VFlagV4) != 0)
        {
            // IPv4 lives in the last 4 bytes of the 16-byte in4in6 union, network order.
            address = NetAddress.FromV4(BinaryPrimitives.ReadUInt32BigEndian(info[(OffLAddr + 12)..]));
        }
        else if ((vflag & VFlagV6) != 0)
        {
            address = NetAddress.FromV6(info.Slice(OffLAddr, 16));
        }
        else
        {
            return false;
        }

        PortState state = PortState.None;
        if (protocol == PortProtocol.Tcp && kind == KindTcp)
        {
            state = MapState(BinaryPrimitives.ReadInt32LittleEndian(info[OffTcpState..]));
        }

        entry = new PortEntry(protocol, port, address, pid, state);
        return true;
    }

    private static PortState MapState(int s) => s switch
    {
        0 => PortState.Closed,
        1 => PortState.Listen,
        2 => PortState.SynSent,
        3 => PortState.SynReceived,
        4 => PortState.Established,
        5 => PortState.CloseWait,
        6 => PortState.FinWait1,
        7 => PortState.Closing,
        8 => PortState.LastAck,
        9 => PortState.FinWait2,
        10 => PortState.TimeWait,
        _ => PortState.None,
    };
}
