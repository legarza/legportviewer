// SPDX-License-Identifier: Apache-2.0
using System.Buffers.Binary;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Scanning;

namespace LEGPortViewer.Tests;

public class WindowsTableParserTests
{
    [Fact]
    public void ParsesTcp4Row()
    {
        byte[] t = new byte[4 + 24];
        BinaryPrimitives.WriteUInt32LittleEndian(t, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(t.AsSpan(4), 2);          // LISTEN
        t[8] = 127; t[9] = 0; t[10] = 0; t[11] = 1;                       // 127.0.0.1
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(12), 5432);        // port, network order
        BinaryPrimitives.WriteUInt32LittleEndian(t.AsSpan(24), 4321);     // pid

        var list = new List<PortEntry>();
        WindowsTableParser.ParseTcp4(t, list);
        var e = Assert.Single(list);
        Assert.Equal(5432, e.Port);
        Assert.Equal(4321, e.Pid);
        Assert.Equal(PortState.Listen, e.State);
        Assert.Equal("127.0.0.1", e.LocalAddress.ToString());
    }

    [Fact]
    public void ParsesUdp6RowAndSkipsTruncatedTable()
    {
        byte[] t = new byte[4 + 28];
        BinaryPrimitives.WriteUInt32LittleEndian(t, 1);
        t[4 + 15] = 1;                                                    // ::1
        BinaryPrimitives.WriteUInt16BigEndian(t.AsSpan(4 + 20), 5353);
        BinaryPrimitives.WriteUInt32LittleEndian(t.AsSpan(4 + 24), 77);

        var list = new List<PortEntry>();
        WindowsTableParser.ParseUdp6(t, list);
        var e = Assert.Single(list);
        Assert.Equal(PortProtocol.Udp, e.Protocol);
        Assert.Equal(5353, e.Port);
        Assert.Equal("::1", e.LocalAddress.ToString());

        list.Clear();
        WindowsTableParser.ParseUdp6(t.AsSpan(0, 20), list);  // header claims 1 row, body too short
        Assert.Empty(list);
    }

    [Fact]
    public void ParsesTcp6AndUdp4()
    {
        byte[] t6 = new byte[4 + 56];
        BinaryPrimitives.WriteUInt32LittleEndian(t6, 1);
        BinaryPrimitives.WriteUInt16BigEndian(t6.AsSpan(4 + 20), 443);
        BinaryPrimitives.WriteUInt32LittleEndian(t6.AsSpan(4 + 48), 5);   // ESTABLISHED
        BinaryPrimitives.WriteUInt32LittleEndian(t6.AsSpan(4 + 52), 9);
        var list = new List<PortEntry>();
        WindowsTableParser.ParseTcp6(t6, list);
        Assert.Equal(PortState.Established, list[0].State);
        Assert.Equal(9, list[0].Pid);

        byte[] u4 = new byte[4 + 12];
        BinaryPrimitives.WriteUInt32LittleEndian(u4, 1);
        BinaryPrimitives.WriteUInt16BigEndian(u4.AsSpan(8), 53);
        list.Clear();
        WindowsTableParser.ParseUdp4(u4, list);
        Assert.Equal(53, list[0].Port);
    }
}
