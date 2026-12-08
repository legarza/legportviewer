// SPDX-License-Identifier: Apache-2.0
using System.ComponentModel;
using System.Diagnostics;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Text;

namespace LEGPortViewer.Core.Scanning;

/// <summary>
/// macOS scanner: runs <c>lsof -i -P -n -F pcfnPT</c> (the base <c>pcn</c> field set plus fd, protocol and TCP state,
/// which lsof needs to emit protocol and state) and parses the stream asynchronously.
/// </summary>
public sealed class MacPortScanner : IPortScanner
{
    private readonly ChunkedLineReader _lines = new();
    private bool _disposed;

    public async ValueTask ScanAsync(List<PortEntry> results, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        results.Clear();

        var psi = new ProcessStartInfo("lsof")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add("-P");
        psi.ArgumentList.Add("-n");
        psi.ArgumentList.Add("-F");
        psi.ArgumentList.Add("pcfnPT");

        try
        {
            using Process process = Process.Start(psi) ?? throw new InvalidOperationException("Could not start lsof.");
            try
            {
                Task stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellationToken);
                await MacLsofParser.ParseAsync(process.StandardOutput, _lines, results, cancellationToken).ConfigureAwait(false);
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
                await stderr.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }

                throw;
            }
        }
        catch (Win32Exception)
        {
            // lsof missing: report an empty snapshot instead of crashing the monitor.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lines.Dispose();
    }
}
