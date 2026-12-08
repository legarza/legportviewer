// SPDX-License-Identifier: Apache-2.0
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Scanning;

namespace LEGPortViewer.Tests;

public class MacLsofParserTests
{
    [Fact]
    public void ParsesFieldStream()
    {
        const string output =
            "p100\ncnode\nf20\nPTCP\nn*:3000\nTST=LISTEN\nTQR=0\n" +
            "f21\nPTCP\nn127.0.0.1:3000->127.0.0.1:50000\nTST=ESTABLISHED\n" +
            "p200\ncmDNS\nf5\nPUDP\nn*:5353\n" +
            "f6\nPUDP\nn*:*\n" +
            "f7\nPTCP\nn[::1]:8080\nTST=LISTEN\n";

        var results = new List<PortEntry>();
        var parser = new MacLsofParser();
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            parser.Feed(line, results);
        }

        parser.Complete(results);

        Assert.Equal(4, results.Count);
        Assert.Equal((PortProtocol.Tcp, (ushort)3000, 100, PortState.Listen), (results[0].Protocol, results[0].Port, results[0].Pid, results[0].State));
        Assert.Equal(PortState.Established, results[1].State);
        Assert.Equal((PortProtocol.Udp, (ushort)5353, 200), (results[2].Protocol, results[2].Port, results[2].Pid));
        Assert.Equal("::1", results[3].LocalAddress.ToString());
        Assert.Equal(200 + 0, results[2].Pid);
    }
}
