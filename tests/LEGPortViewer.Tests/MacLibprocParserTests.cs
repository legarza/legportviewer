// SPDX-License-Identifier: Apache-2.0
using System.Buffers.Binary;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Scanning;

namespace LEGPortViewer.Tests;

public class MacLibprocParserTests
{
    private static byte[] Build(int kind, int proto, int family, ushort port, byte vflag, int tcpState)
    {
        var b = new byte[792];
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(180), proto);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(184), family);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(256), kind);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(268), BinaryPrimitives.ReverseEndianness(port));
        b[288] = vflag;
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(344), tcpState);
        return b;
    }

    [Fact]
    public void ParsesTcpV4Listen()
    {
        byte[] b = Build(2, 6, 2, 3000, 1, 1);
        b[312 + 12] = 127; b[312 + 15] = 1;
        Assert.True(MacLibprocParser.TryParse(b, 42, out PortEntry e));
        Assert.Equal((PortProtocol.Tcp, (ushort)3000, 42, PortState.Listen), (e.Protocol, e.Port, e.Pid, e.State));
        Assert.Equal("127.0.0.1", e.LocalAddress.ToString());
    }

    [Fact]
    public void ParsesUdpV6()
    {
        byte[] b = Build(1, 17, 30, 5353, 2, 0);
        b[312 + 15] = 1;
        Assert.True(MacLibprocParser.TryParse(b, 7, out PortEntry e));
        Assert.Equal(PortProtocol.Udp, e.Protocol);
        Assert.Equal(PortState.None, e.State);
        Assert.Equal("::1", e.LocalAddress.ToString());
    }

    [Fact]
    public void RejectsUnboundAndNonInet()
    {
        Assert.False(MacLibprocParser.TryParse(Build(2, 6, 2, 0, 1, 1), 1, out _));
        Assert.False(MacLibprocParser.TryParse(Build(3, 6, 1, 80, 1, 1), 1, out _));
        Assert.False(MacLibprocParser.TryParse(new byte[10], 1, out _));
    }
}
