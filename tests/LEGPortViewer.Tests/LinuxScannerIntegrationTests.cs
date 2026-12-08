// SPDX-License-Identifier: Apache-2.0
using System.Net;
using System.Net.Sockets;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Scanning;
using LEGPortViewer.Core.Services;

namespace LEGPortViewer.Tests;

public class LinuxScannerIntegrationTests
{
    [Fact]
    public async Task FindsOwnListeningSocket()
    {
        if (!OperatingSystem.IsLinux()) return;

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        ushort port = (ushort)((IPEndPoint)listener.LocalEndpoint).Port;

        using var scanner = new LinuxPortScanner();
        var results = new List<PortEntry>();
        await scanner.ScanAsync(results, CancellationToken.None);

        Assert.Contains(results, e => e.Protocol == PortProtocol.Tcp && e.Port == port &&
                                      e.State == PortState.Listen && e.Pid == Environment.ProcessId);

        // Second scan reuses handles and caches.
        await scanner.ScanAsync(results, CancellationToken.None);
        Assert.Contains(results, e => e.Port == port);
    }

    [Fact]
    public void ParsesSocketLink()
    {
        Assert.True(LinuxPortScanner.TryParseSocketInode("socket:[12345]"u8, out long inode));
        Assert.Equal(12345, inode);
        Assert.False(LinuxPortScanner.TryParseSocketInode("pipe:[12345]"u8, out _));
        Assert.False(LinuxPortScanner.TryParseSocketInode("socket:[abc]"u8, out _));
    }

    [Fact]
    public void WellKnownServices()
    {
        Assert.Equal("PostgreSQL", Core.Services.WellKnownServices.Get(5432));
        Assert.Equal("Redis", Core.Services.WellKnownServices.Get(6379));
        Assert.Null(Core.Services.WellKnownServices.Get(54321));
    }
}
