// SPDX-License-Identifier: Apache-2.0
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Scanning;
using LEGPortViewer.Core.Text;

namespace LEGPortViewer.Tests;

public class LinuxProcNetParserTests
{
    private const string Header = "  sl  local_address rem_address   st tx_queue rx_queue tr tm->when retrnsmt   uid  timeout inode\n";
    private const string ListenLine = "   0: 0100007F:1F90 00000000:0000 0A 00000000:00000000 00:00000000 00000000  1000        0 12345 1 0000000000000000 100 0 0 10 0\n";
    private const string EstabLine = "   1: 0100007F:D2F0 0100007F:1F90 01 00000000:00000000 00:00000000 00000000  1000        0 22222 1 0000000000000000 20 4 30 10 -1\n";
    private const string TimeWaitLine = "   2: 0100007F:D2F1 0100007F:1F90 06 00000000:00000000 03:000001A3 00000000     0        0 0 3 0000000000000000\n";

    [Fact]
    public void ParsesIpv4Listen()
    {
        Assert.True(LinuxProcNetParser.TryParseLine(ListenLine.AsSpan().TrimEnd('\n'), PortProtocol.Tcp, false, out var row));
        Assert.Equal(8080, row.Entry.Port);
        Assert.Equal(PortState.Listen, row.Entry.State);
        Assert.Equal("127.0.0.1", row.Entry.LocalAddress.ToString());
        Assert.Equal(12345, row.Inode);
        Assert.True(row.Entry.LocalAddress.IsLoopback);
    }

    [Fact]
    public void ParsesIpv6Loopback()
    {
        const string line = "   0: 00000000000000000000000001000000:0016 00000000000000000000000000000000:0000 0A 00000000:00000000 00:00000000 00000000     0        0 999 1 0000000000000000 100 0 0 10 0";
        Assert.True(LinuxProcNetParser.TryParseLine(line, PortProtocol.Tcp, true, out var row));
        Assert.Equal(22, row.Entry.Port);
        Assert.Equal("::1", row.Entry.LocalAddress.ToString());
        Assert.True(row.Entry.LocalAddress.IsV6);
    }

    [Fact]
    public void UdpHasNoState()
    {
        const string line = "  10: 00000000:0035 00000000:0000 07 00000000:00000000 00:00000000 00000000   101        0 4242 2 0000000000000000 0";
        Assert.True(LinuxProcNetParser.TryParseLine(line, PortProtocol.Udp, false, out var row));
        Assert.Equal(PortState.None, row.Entry.State);
        Assert.Equal(53, row.Entry.Port);
        Assert.True(row.Entry.LocalAddress.IsAny);
    }

    [Fact]
    public void SkipsHeaderTimeWaitAndGarbage()
    {
        var rows = new List<ProcNetRow>();
        using var lines = new ChunkedLineReader();
        using var reader = new StringReader(Header + ListenLine + EstabLine + TimeWaitLine + "garbage\n");
        LinuxProcNetParser.ParseAll(reader, lines, PortProtocol.Tcp, false, rows);
        Assert.Equal(2, rows.Count);
        Assert.Equal(PortState.Established, rows[1].Entry.State);
    }

    [Fact]
    public void ParseAllIsZeroAllocationAfterWarmup()
    {
        string text = Header + string.Concat(Enumerable.Repeat(ListenLine, 200));
        var rows = new List<ProcNetRow>(512);
        using var lines = new ChunkedLineReader();

        void Run()
        {
            rows.Clear();
            using var reader = new StringReader(text);
            LinuxProcNetParser.ParseAll(reader, lines, PortProtocol.Tcp, false, rows);
        }

        Run();
        Run();
        Assert.Equal(200, rows.Count);

        // Measure the parse loop itself with a reader created outside the window.
        var r = new StringReader(text);
        long before = GC.GetAllocatedBytesForCurrentThread();
        rows.Clear();
        LinuxProcNetParser.ParseAll(r, lines, PortProtocol.Tcp, false, rows);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(200, rows.Count);
        Assert.Equal(0, allocated);
    }
}
