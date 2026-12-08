// SPDX-License-Identifier: Apache-2.0
using LEGPortViewer.Core.Models;

namespace LEGPortViewer.Core.Scanning;

/// <summary>Reads the OS socket tables into a caller-owned, reusable list.</summary>
public interface IPortScanner : IDisposable
{
    /// <summary>Clears <paramref name="results"/> and fills it with the current sockets.</summary>
    ValueTask ScanAsync(List<PortEntry> results, CancellationToken cancellationToken);
}
